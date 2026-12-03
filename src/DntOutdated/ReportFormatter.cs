using System.Text;

namespace DntOutdated;

internal static class ReportFormatter
{
    private const string IdHeader = "Package Id";
    private const string InstalledHeader = "Installed";
    private const string LatestHeader = "Latest";
    private const int Gap = 2;

    public static string Format(IReadOnlyList<ToolStatus> statuses)
    {
        ArgumentNullException.ThrowIfNull(statuses);

        if (statuses.Count == 0)
        {
            return "No global tools are installed.\n";
        }

        var rows = statuses
            .Where(s => s.IsOutdated || s.IsUnknown)
            .OrderBy(s => s.Id, StringComparer.Ordinal)
            .ToArray();
        if (rows.Length == 0)
        {
            return $"All {statuses.Count} global tools are up to date.\n";
        }

        var idWidth = Math.Max(IdHeader.Length, rows.Max(r => r.Id.Length)) + Gap;
        var installedWidth =
            Math.Max(InstalledHeader.Length, rows.Max(r => r.Installed.Length)) + Gap;

        var sb = new StringBuilder();
        sb.Append(IdHeader.PadRight(idWidth))
            .Append(InstalledHeader.PadRight(installedWidth))
            .Append(LatestHeader)
            .Append('\n');
        foreach (var row in rows)
        {
            sb.Append(row.Id.PadRight(idWidth))
                .Append(row.Installed.PadRight(installedWidth))
                .Append(row.Latest ?? "?")
                .Append('\n');
        }

        return sb.ToString();
    }
}
