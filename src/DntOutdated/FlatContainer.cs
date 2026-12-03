using System.Text.Json;

namespace DntOutdated;

internal static class FlatContainer
{
    public const int MaxVersionLength = 128;

    /// <summary>Returns the highest version in a flat container index.json, or null when no version qualifies.</summary>
    public static string? FindLatest(ReadOnlySpan<byte> json, bool allowPrerelease)
    {
        var reader = new Utf8JsonReader(json);
        reader.Read();

        Span<char> best = stackalloc char[MaxVersionLength];
        Span<char> candidate = stackalloc char[MaxVersionLength];
        var bestLength = 0;

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var isVersions = reader.ValueTextEquals("versions"u8);
            reader.Read();
            if (!isVersions || reader.TokenType != JsonTokenType.StartArray)
            {
                reader.Skip();
                continue;
            }

            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType != JsonTokenType.String)
                {
                    reader.Skip();
                    continue;
                }

                var version = candidate[..CopyVersion(ref reader, candidate)];
                if (
                    (allowPrerelease || !SemVer.IsPrerelease(version))
                    && (bestLength == 0 || SemVer.Compare(version, best[..bestLength]) > 0)
                )
                {
                    version.CopyTo(best);
                    bestLength = version.Length;
                }
            }
        }

        return bestLength == 0 ? null : new string(best[..bestLength]);
    }

    // Escaped text is longer than the value, so measure after unescaping. Returns 0 when it does not fit; an empty version never wins.
    private static int CopyVersion(ref Utf8JsonReader reader, scoped Span<char> destination)
    {
        if (reader.ValueSpan.Length <= destination.Length)
        {
            return reader.CopyString(destination);
        }

        var unescaped = reader.GetString()!;
        if (unescaped.Length > destination.Length)
        {
            return 0;
        }

        unescaped.CopyTo(destination);
        return unescaped.Length;
    }
}
