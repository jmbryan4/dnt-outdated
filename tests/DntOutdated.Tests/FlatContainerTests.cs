using System.Text;
using System.Text.Json;

namespace DntOutdated.Tests;

public sealed class FlatContainerTests
{
    // Decoys: a reader that does not stop at top-level "versions" picks one of these 99x versions.
    private static readonly string[] NoiseProperties =
    [
        "\"meta\":{\"versions\":[\"999.0.0\"]}",
        "\"Versions\":[\"998.0.0\"]",
        "\"versionsX\":[\"997.0.0\"]",
        "\"count\":42",
        "\"items\":[{\"versions\":[]},[\"996.0.0\"],null,true]",
        "\"note\":\"versions\"",
    ];

    private static readonly string[] JunkElements =
    [
        "42",
        "null",
        "true",
        "{\"v\":\"995.0.0\"}",
        "[\"994.0.0\"]",
    ];

    private static string Quote(string s, bool escape) =>
        escape ? "\"" + string.Concat(s.Select(c => $"\\u{(int)c:x4}")) + "\"" : "\"" + s + "\"";

    private static byte[] BuildIndex(
        string[] versions,
        int[] noise,
        int[] junk,
        bool escape,
        int position
    )
    {
        var elements = versions.Select(v => Quote(v, escape)).ToList();
        foreach (var j in junk)
        {
            elements.Insert(j % (elements.Count + 1), JunkElements[j % JunkElements.Length]);
        }

        var properties = noise.Select(n => NoiseProperties[n]).ToList();
        properties.Insert(
            position % (properties.Count + 1),
            $"{Quote("versions", escape)}:[{string.Join(',', elements)}]"
        );
        return Encoding.UTF8.GetBytes("{" + string.Join(',', properties) + "}");
    }

    [Fact]
    public void FindLatest_returns_the_highest_qualifying_version() =>
        Gen.Select(
                Gens.Version.Array[0, 25],
                Gen.Int[0, NoiseProperties.Length - 1].Array[0, 4],
                Gen.Int[0, 100].Array[0, 3],
                Gen.Bool,
                Gen.Bool,
                Gen.Int[0, 100]
            )
            .Sample(
                (versions, noise, junk, escape, allowPrerelease, position) =>
                {
                    var json = BuildIndex(versions, noise, junk, escape, position);
                    var actual = FlatContainer.FindLatest(json, allowPrerelease);
                    var expected = Gens.ExpectedLatest(versions, allowPrerelease);
                    return Gens.SameVersion(actual, expected)
                        && (actual is null || versions.Contains(actual));
                },
                iter: 5_000
            );

    [Fact]
    public void FindLatest_ignores_input_order() =>
        Gen.Select(Gens.Version.Array[1, 20], Gen.Bool)
            .Sample(
                (versions, allowPrerelease) =>
                {
                    var forward = FlatContainer.FindLatest(
                        BuildIndex(versions, [], [], false, 0),
                        allowPrerelease
                    );
                    var reversed = FlatContainer.FindLatest(
                        BuildIndex([.. versions.Reverse()], [], [], false, 0),
                        allowPrerelease
                    );
                    return Gens.SameVersion(forward, reversed);
                }
            );

    [Theory]
    [InlineData("""{"versions":["1.0.0","1.2.0","1.10.0","2.0.0-rc.1"]}""", false, "1.10.0")]
    [InlineData("""{"versions":["1.0.0","1.2.0","1.10.0","2.0.0-rc.1"]}""", true, "2.0.0-rc.1")]
    [InlineData("""{"versions":["2.0.0-rc.1"]}""", false, null)]
    [InlineData("""{"versions":[]}""", true, null)]
    [InlineData("""{}""", true, null)]
    [InlineData("""[]""", true, null)]
    [InlineData("""{"versions":"1.0.0"}""", true, null)]
    [InlineData("""{"versions":{"a":"9.0.0"},"x":1}""", true, null)]
    [InlineData("""{"versions":["1.0.0+b\u002Bc"]}""", true, "1.0.0+b+c")]
    [InlineData("""{"versions":[""]}""", true, null)]
    [InlineData("""{"versions":["","1.0.0",""]}""", true, "1.0.0")]
    [InlineData("""{"versions":["1.0.0+a","1.0.0+b","1.0"]}""", true, "1.0.0+a")]
    [InlineData("""["1.0.0"]""", true, null)]
    [InlineData("""[{"versions":["1.0.0"]}]""", true, null)]
    [InlineData("\"1.0.0\"", true, null)]
    public void FindLatest_known_documents(string json, bool allowPrerelease, string? expected) =>
        Assert.Equal(
            expected,
            FlatContainer.FindLatest(Encoding.UTF8.GetBytes(json), allowPrerelease)
        );

    [Fact]
    public void FindLatest_allocates_only_the_result()
    {
        // Every version is exactly at the limit, so a fallback to GetString would allocate once per version.
        var versions = Enumerable
            .Range(0, 200)
            .Select(i =>
            {
                var prefix = $"1.0.{i}-";
                return prefix + new string('a', FlatContainer.MaxVersionLength - prefix.Length);
            });
        var json = Encoding.UTF8.GetBytes(
            $$"""{"versions":[{{string.Join(',', versions.Select(v => $"\"{v}\""))}}]}"""
        );
        FlatContainer.FindLatest(json, true);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var latest = FlatContainer.FindLatest(json, true);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(FlatContainer.MaxVersionLength, latest?.Length);
        Assert.InRange(allocated, 0, 1024);
    }

    [Fact]
    public void FindLatest_skips_versions_longer_than_the_limit()
    {
        var huge = "9." + new string('9', FlatContainer.MaxVersionLength) + ".0";
        var json = Encoding.UTF8.GetBytes($$"""{"versions":["1.0.0","{{huge}}"]}""");
        Assert.Equal("1.0.0", FlatContainer.FindLatest(json, true));
    }

    [Fact]
    public void FindLatest_accepts_a_version_at_exactly_the_limit()
    {
        var atLimit = "1.0.0-" + new string('a', FlatContainer.MaxVersionLength - 6);
        var json = Encoding.UTF8.GetBytes($$"""{"versions":["1.0.0-a","{{atLimit}}"]}""");
        Assert.Equal(atLimit, FlatContainer.FindLatest(json, true));
    }

    [Fact]
    public void FindLatest_measures_the_limit_after_unescaping()
    {
        // Found by CsCheck: escaped text is 144 bytes, but the version is only 24 characters.
        const string version = "466391465.11.7.200174662";
        var escaped = string.Concat(version.Select(c => $"\\u{(int)c:x4}"));
        var json = Encoding.UTF8.GetBytes($$"""{"versions":["{{escaped}}"]}""");
        Assert.Equal(version, FlatContainer.FindLatest(json, false));
    }

    [Fact]
    public void FindLatest_accepts_an_escaped_version_at_exactly_the_limit()
    {
        var atLimit = "1.0.0-" + new string('a', FlatContainer.MaxVersionLength - 6);
        var escaped = string.Concat(atLimit.Select(c => $"\\u{(int)c:x4}"));
        var json = Encoding.UTF8.GetBytes($$"""{"versions":["1.0.0-a","{{escaped}}"]}""");
        Assert.Equal(atLimit, FlatContainer.FindLatest(json, true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FindLatest_returns_null_when_the_only_version_is_too_long(bool escape)
    {
        var tooLong = "1.0.0-" + new string('a', FlatContainer.MaxVersionLength);
        var text = escape ? string.Concat(tooLong.Select(c => $"\\u{(int)c:x4}")) : tooLong;
        var json = Encoding.UTF8.GetBytes($$"""{"versions":["{{text}}"]}""");
        Assert.Null(FlatContainer.FindLatest(json, true));
    }

    [Fact]
    public void FindLatest_skips_escaped_versions_that_stay_too_long_after_unescaping()
    {
        var tooLong = "1.0.0-" + new string('a', FlatContainer.MaxVersionLength);
        var escaped = string.Concat(tooLong.Select(c => $"\\u{(int)c:x4}"));
        var json = Encoding.UTF8.GetBytes($$"""{"versions":["1.0.0","{{escaped}}"]}""");
        Assert.Equal("1.0.0", FlatContainer.FindLatest(json, true));
    }

    [Theory]
    [InlineData("""{"versions":["1.0.0" """)]
    [InlineData("""{"versions":[1.0.0]}""")]
    [InlineData("""{"versions" """)]
    public void FindLatest_throws_JsonException_for_malformed_documents(string json) =>
        Assert.ThrowsAny<JsonException>(() =>
            FlatContainer.FindLatest(Encoding.UTF8.GetBytes(json), true)
        );
}
