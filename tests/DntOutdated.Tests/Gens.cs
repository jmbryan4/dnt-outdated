using System.Globalization;
using NuGet.Versioning;

namespace DntOutdated.Tests;

internal static class Gens
{
    private static readonly Gen<string> Number = Gen.Frequency(
            (6, Gen.Int[0, 12]),
            (1, Gen.Int[0, int.MaxValue])
        )
        .Select(i => i.ToString(CultureInfo.InvariantCulture));

    private static readonly Gen<string> Release = Gen.Frequency(
            (8, Number.Array[3, 4]),
            (1, Number.Array[1, 2])
        )
        .Select(parts => string.Join('.', parts));

    private static readonly Gen<string> Identifier = Gen.Frequency(
        (1, Number),
        (2, Gen.String[Gen.Char["abcABC-0123"], 1, 4])
    );

    private static readonly Gen<string> Label = Gen.Frequency(
        (2, Gen.Const("")),
        (3, Identifier.Array[1, 3].Select(ids => "-" + string.Join('.', ids)))
    );

    private static readonly Gen<string> Metadata = Gen.Frequency(
        (4, Gen.Const("")),
        (1, Gen.String[Gen.Char["abc019"], 1, 4].Select(m => "+" + m))
    );

    /// <summary>Any version string that NuGet.Versioning accepts.</summary>
    public static readonly Gen<string> Version = Gen.Select(Release, Label, Metadata, (r, l, m) =>
            r + l + m
        )
        .Where(v => NuGetVersion.TryParse(v, out _));

    /// <summary>Pairs that often share a release, so the prerelease label decides the order.</summary>
    public static readonly Gen<(string, string)> VersionPair = Gen.Frequency(
        (1, Gen.Select(Version, Version)),
        (
            3,
            Gen.Select(
                    Release,
                    Gen.Bool,
                    Label,
                    Label,
                    Metadata,
                    Metadata,
                    (r, pad, l1, l2, m1, m2) =>
                        (r + l1 + m1, (pad && r.Count(c => c == '.') < 3 ? r + ".0" : r) + l2 + m2)
                )
                .Where(p =>
                    NuGetVersion.TryParse(p.Item1, out _) && NuGetVersion.TryParse(p.Item2, out _)
                )
        )
    );

    public static NuGetVersion Parse(string version) => NuGetVersion.Parse(version);

    public static bool SameVersion(string? x, string? y) =>
        x is null || y is null ? x == y : VersionComparer.Default.Equals(Parse(x), Parse(y));

    /// <summary>Reference result: the highest qualifying version by NuGet.Versioning.</summary>
    public static string? ExpectedLatest(IEnumerable<string> versions, bool allowPrerelease) =>
        versions
            .Where(v => allowPrerelease || !Parse(v).IsPrerelease)
            .OrderBy(Parse, VersionComparer.Default)
            .LastOrDefault();
}
