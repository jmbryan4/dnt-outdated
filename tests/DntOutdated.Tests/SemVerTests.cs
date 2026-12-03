namespace DntOutdated.Tests;

public sealed class SemVerTests
{
    [Fact]
    public void Compare_matches_NuGet_Versioning() =>
        Gens.VersionPair.Sample(
            (x, y) => SemVer.Compare(x, y) == Math.Sign(Gens.Parse(x).CompareTo(Gens.Parse(y))),
            iter: 20_000
        );

    [Fact]
    public void Compare_is_antisymmetric_and_reflexive() =>
        Gens.VersionPair.Sample(
            (x, y) => SemVer.Compare(x, y) == -SemVer.Compare(y, x) && SemVer.Compare(x, x) == 0,
            iter: 5_000
        );

    [Fact]
    public void IsPrerelease_matches_NuGet_Versioning() =>
        Gens.Version.Sample(v => SemVer.IsPrerelease(v) == Gens.Parse(v).IsPrerelease, iter: 5_000);

    [Theory]
    [InlineData("1.0.0", "1.0.0", 0)]
    [InlineData("1.0.0", "1.0", 0)]
    [InlineData("1.0.0.0", "1.0.0", 0)]
    [InlineData("1.0.0+meta", "1.0.0", 0)]
    [InlineData("1.0.0-ALPHA", "1.0.0-alpha", 0)]
    [InlineData("1.0.1", "1.0.0", 1)]
    [InlineData("1.0.0.1", "1.0.0", 1)]
    [InlineData("10.0.0", "9.0.0", 1)]
    [InlineData("1.0.0", "1.0.0-rc.1", 1)]
    [InlineData("1.0.0-rc.10", "1.0.0-rc.9", 1)]
    [InlineData("1.0.0-rc.1.1", "1.0.0-rc.1", 1)]
    [InlineData("1.0.0-beta", "1.0.0-alpha", 1)]
    [InlineData("1.0.0-alpha", "1.0.0-1", 1)]
    [InlineData("1.0.0-beta+zzz", "1.0.0-beta.1", -1)]
    [InlineData("5.13.0-1.26514.10", "5.13.0-1.26514.9", 1)]
    [InlineData("99999999999999999999.0.0", "99999999999999999998.0.0", 1)]
    [InlineData("6.0.0--2", "6.0.0-10", -1)]
    [InlineData("1.0.0-2", "1.0.0-10", -1)]
    [InlineData("1.1-a", "1.1.0-b", -1)]
    [InlineData("1.0.0-alpha", "1.0.0--1", 1)]
    [InlineData("1.0.0-2147483648", "1.0.0-2147483647", 1)]
    public void Compare_known_pairs(string x, string y, int expected)
    {
        Assert.Equal(expected, SemVer.Compare(x, y));
        Assert.Equal(-expected, SemVer.Compare(y, x));
    }

    [Theory]
    [InlineData("1.0.0", false)]
    [InlineData("1.0.0-rc.1", true)]
    [InlineData("1.0.0+build-5", false)]
    [InlineData("1.0.0-rc+build-5", true)]
    public void IsPrerelease_known_values(string version, bool expected) =>
        Assert.Equal(expected, SemVer.IsPrerelease(version));
}
