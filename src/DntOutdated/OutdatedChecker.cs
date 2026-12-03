using System.Text.Json;

namespace DntOutdated;

internal sealed record ToolStatus(string Id, string Installed, string? Latest)
{
    public bool IsUnknown => Latest is null;

    public bool IsOutdated => Latest is not null && SemVer.Compare(Latest, Installed) > 0;
}

internal static class OutdatedChecker
{
    public static Task<ToolStatus[]> CheckAsync(
        HttpClient http,
        IReadOnlyList<InstalledTool> tools,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(tools);

        var lookups = new Task<ToolStatus>[tools.Count];
        for (var i = 0; i < lookups.Length; i++)
        {
            lookups[i] = CheckOneAsync(http, tools[i], cancellationToken);
        }

        return Task.WhenAll(lookups);
    }

    private static async Task<ToolStatus> CheckOneAsync(
        HttpClient http,
        InstalledTool tool,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var response = await http.GetAsync($"{tool.Id}/index.json", cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new ToolStatus(tool.Id, tool.Version, null);
            }

            var json = await response
                .Content.ReadAsByteArrayAsync(cancellationToken)
                .ConfigureAwait(false);
            return new ToolStatus(
                tool.Id,
                tool.Version,
                FlatContainer.FindLatest(json, SemVer.IsPrerelease(tool.Version))
            );
        }
        catch (Exception e)
            when (e is HttpRequestException or JsonException
                || (e is TaskCanceledException && !cancellationToken.IsCancellationRequested)
            )
        {
            return new ToolStatus(tool.Id, tool.Version, null);
        }
    }
}
