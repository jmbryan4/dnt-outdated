using System.Globalization;

namespace DntOutdated;

/// <summary>NuGet version order: numeric release parts, then SemVer 2 prerelease labels. Build metadata is ignored.</summary>
internal static class SemVer
{
    public static bool IsPrerelease(ReadOnlySpan<char> version) =>
        StripMetadata(version).Contains('-');

    public static int Compare(ReadOnlySpan<char> x, ReadOnlySpan<char> y)
    {
        Split(StripMetadata(x), out var xRelease, out var xLabel);
        Split(StripMetadata(y), out var yRelease, out var yLabel);

        var result = CompareRelease(xRelease, yRelease);
        if (result != 0)
        {
            return result;
        }

        return (xLabel.IsEmpty, yLabel.IsEmpty) switch
        {
            (true, true) => 0,
            (true, false) => 1,
            (false, true) => -1,
            _ => CompareLabels(xLabel, yLabel),
        };
    }

    private static ReadOnlySpan<char> StripMetadata(ReadOnlySpan<char> version)
    {
        var plus = version.IndexOf('+');

        // Stryker disable once Equality : a valid version never starts with '+', so plus is never 0.
        return plus >= 0 ? version[..plus] : version;
    }

    private static void Split(
        ReadOnlySpan<char> version,
        out ReadOnlySpan<char> release,
        out ReadOnlySpan<char> label
    )
    {
        var dash = version.IndexOf('-');

        // Stryker disable once Equality : a valid version never starts with '-', so dash is never 0.
        if (dash < 0)
        {
            release = version;
            label = [];
            return;
        }

        release = version[..dash];
        label = version[(dash + 1)..];
    }

    private static int CompareRelease(ReadOnlySpan<char> x, ReadOnlySpan<char> y)
    {
        var xParts = x.Split('.');
        var yParts = y.Split('.');
        while (true)
        {
            var xHas = xParts.MoveNext();
            var yHas = yParts.MoveNext();
            if (!xHas && !yHas)
            {
                return 0;
            }

            // A missing part is empty, which CompareNumeric treats as zero.
            var result = CompareNumeric(
                xHas ? x[xParts.Current] : [],
                yHas ? y[yParts.Current] : []
            );
            if (result != 0)
            {
                return result;
            }
        }
    }

    private static int CompareLabels(ReadOnlySpan<char> x, ReadOnlySpan<char> y)
    {
        var xParts = x.Split('.');
        var yParts = y.Split('.');
        while (true)
        {
            var xHas = xParts.MoveNext();
            var yHas = yParts.MoveNext();
            if (!xHas || !yHas)
            {
                return xHas.CompareTo(yHas);
            }

            var xPart = x[xParts.Current];
            var yPart = y[yParts.Current];

            // Same rule as NuGet.Versioning: int.TryParse decides, so "-2" is a number and huge values are text.
            var xIsInt = int.TryParse(
                xPart,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var xInt
            );
            var yIsInt = int.TryParse(
                yPart,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var yInt
            );
            var result = (xIsInt, yIsInt) switch
            {
                (true, true) => xInt.CompareTo(yInt),
                (true, false) => -1,
                (false, true) => 1,
                _ => Math.Sign(xPart.CompareTo(yPart, StringComparison.OrdinalIgnoreCase)),
            };
            if (result != 0)
            {
                return result;
            }
        }
    }

    // Digit strings compare by length after leading zeros go, so values never overflow.
    private static int CompareNumeric(ReadOnlySpan<char> x, ReadOnlySpan<char> y)
    {
        x = x.TrimStart('0');
        y = y.TrimStart('0');
        return x.Length != y.Length
            ? x.Length.CompareTo(y.Length)
            : Math.Sign(x.SequenceCompareTo(y));
    }
}
