namespace DntOutdated.Tests;

internal sealed class FakeHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send
) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) => send(request, cancellationToken);

    public static FakeHandler FromIndexes(IReadOnlyDictionary<string, string> indexes) =>
        new(
            (request, _) =>
            {
                var id = request.RequestUri!.Segments[^2].TrimEnd('/');
                return Task.FromResult(
                    indexes.TryGetValue(id, out var json)
                        ? new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                        {
                            Content = new StringContent(json),
                        }
                        : new HttpResponseMessage(System.Net.HttpStatusCode.NotFound)
                );
            }
        );
}
