namespace DntOutdated.Tests;

public sealed class ReportFormatterTests
{
    private static readonly Gen<ToolStatus[]> Statuses = Gen.Select(
            Gen.String[Gen.Char["abcdef.-"], 1, 30],
            Gens.Version,
            Gens.Version.Null(),
            (id, installed, latest) => new ToolStatus(id, installed, latest)
        )
        .Array[1, 15]
        .Select(s => s.DistinctBy(x => x.Id, StringComparer.Ordinal).ToArray());

    private static bool ExpectedRow(ToolStatus s) =>
        s.Latest is null || Gens.Parse(s.Latest) > Gens.Parse(s.Installed);

    [Fact]
    public void Format_lists_outdated_and_unknown_tools_in_aligned_sorted_columns() =>
        Statuses.Sample(
            statuses =>
            {
                var text = ReportFormatter.Format(statuses);
                var expected = statuses
                    .Where(ExpectedRow)
                    .OrderBy(s => s.Id, StringComparer.Ordinal)
                    .ToArray();
                if (expected.Length == 0)
                {
                    Assert.Equal($"All {statuses.Length} global tools are up to date.\n", text);
                    return;
                }

                Assert.EndsWith("\n", text, StringComparison.Ordinal);
                var lines = text[..^1].Split('\n');
                Assert.Equal(expected.Length + 1, lines.Length);

                var installedAt = lines[0].IndexOf("Installed", StringComparison.Ordinal);
                var latestAt = lines[0].IndexOf("Latest", StringComparison.Ordinal);
                Assert.StartsWith("Package Id", lines[0], StringComparison.Ordinal);
                Assert.True(installedAt >= "Package Id".Length + 2);
                for (var i = 0; i < expected.Length; i++)
                {
                    var line = lines[i + 1];
                    Assert.Equal(expected[i].Id, line[..installedAt].TrimEnd());
                    Assert.Equal(expected[i].Installed, line[installedAt..latestAt].TrimEnd());
                    Assert.Equal(expected[i].Latest ?? "?", line[latestAt..]);
                    Assert.Equal("  ", line[(installedAt - 2)..installedAt]);
                    Assert.Equal("  ", line[(latestAt - 2)..latestAt]);
                }

                Assert.True(
                    expected.Any(r => r.Id.Length + 2 == installedAt)
                        || installedAt == "Package Id".Length + 2
                );
                Assert.True(
                    expected.Any(r => installedAt + r.Installed.Length + 2 == latestAt)
                        || latestAt == installedAt + "Installed".Length + 2
                );
            },
            iter: 2_000
        );

    [Fact]
    public void Format_rejects_null() =>
        Assert.Equal(
            "statuses",
            Assert.Throws<ArgumentNullException>(() => ReportFormatter.Format(null!)).ParamName
        );

    [Fact]
    public void Format_with_no_tools() =>
        Assert.Equal("No global tools are installed.\n", ReportFormatter.Format([]));
}
