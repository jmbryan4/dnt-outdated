using System.Net;
using System.Text;

namespace DntOutdated;

internal static class App
{
    public static readonly Uri FlatContainer = new("https://api.nuget.org/v3-flatcontainer/");

    public static async Task<int> RunAsync(
        string storePath,
        HttpMessageHandler handler,
        Stream stdout,
        TextWriter stderr,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        if (!Directory.Exists(storePath))
        {
            await stderr
                .WriteLineAsync($"No global tool store at {storePath}")
                .ConfigureAwait(false);
            return 1;
        }

        var tools = ToolStore.Read(storePath);
        using var http = CreateClient(handler);
        var statuses = await OutdatedChecker
            .CheckAsync(http, tools, cancellationToken)
            .ConfigureAwait(false);
        await stdout
            .WriteAsync(Encoding.UTF8.GetBytes(ReportFormatter.Format(statuses)), cancellationToken)
            .ConfigureAwait(false);
        return 0;
    }

    public static HttpClient CreateClient(HttpMessageHandler handler) =>
        new(handler)
        {
            BaseAddress = FlatContainer,
            DefaultRequestVersion = HttpVersion.Version20,
            Timeout = TimeSpan.FromSeconds(15),
        };

    public static SocketsHttpHandler CreateHandler() =>
        new() { EnableMultipleHttp2Connections = true };
}
