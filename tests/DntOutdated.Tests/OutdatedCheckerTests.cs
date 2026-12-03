using System.Net;
using System.Text.Json;

namespace DntOutdated.Tests;

public sealed class OutdatedCheckerTests
{
    private enum Outcome
    {
        Ok,
        NotFound,
        ServerError,
        BadJson,
        Throws,
    }

    private static readonly Gen<(InstalledTool Tool, Outcome Outcome, string[] Versions)[]> Cases =
        Gen.Select(Gens.Version, Gen.Enum<Outcome>(), Gens.Version.Array[0, 10])
            .Array[0, 12]
            .Select(cases =>
                cases
                    .Select((c, i) => (new InstalledTool($"tool{i}", c.Item1), c.Item2, c.Item3))
                    .ToArray()
            );

    private static HttpResponseMessage Respond(Outcome outcome, string[] versions) =>
        outcome switch
        {
            Outcome.Ok => new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { versions })),
            },
            Outcome.NotFound => new(HttpStatusCode.NotFound),
            Outcome.ServerError => new(HttpStatusCode.InternalServerError),
            Outcome.BadJson => new(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"versions\":["),
            },
            _ => throw new HttpRequestException("network down"),
        };

    [Fact]
    public async Task CheckAsync_reports_the_latest_version_or_unknown_for_each_tool() =>
        await Cases.SampleAsync(
            async cases =>
            {
                var byId = cases.ToDictionary(c => c.Tool.Id);
                using var http = App.CreateClient(
                    new FakeHandler(
                        (request, _) =>
                        {
                            var id = request.RequestUri!.Segments[^2].TrimEnd('/');
                            return Task.FromResult(Respond(byId[id].Outcome, byId[id].Versions));
                        }
                    )
                );

                var statuses = await OutdatedChecker.CheckAsync(
                    http,
                    [.. cases.Select(c => c.Tool)],
                    TestContext.Current.CancellationToken
                );

                Assert.Equal(cases.Length, statuses.Length);
                for (var i = 0; i < cases.Length; i++)
                {
                    var (tool, outcome, versions) = cases[i];
                    var expected =
                        outcome == Outcome.Ok
                            ? Gens.ExpectedLatest(versions, Gens.Parse(tool.Version).IsPrerelease)
                            : null;
                    Assert.Equal(tool.Id, statuses[i].Id);
                    Assert.Equal(tool.Version, statuses[i].Installed);
                    Assert.True(
                        Gens.SameVersion(expected, statuses[i].Latest),
                        $"{tool}: expected {expected}, got {statuses[i].Latest}"
                    );
                }
            },
            iter: 300
        );

    [Fact]
    public async Task CheckAsync_requests_the_flat_container_index_over_HTTP2()
    {
        HttpRequestMessage? seen = null;
        using var http = App.CreateClient(
            new FakeHandler(
                (request, _) =>
                {
                    seen = request;
                    return Task.FromResult(
                        new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent("""{"versions":["1.0.0"]}"""),
                        }
                    );
                }
            )
        );

        await OutdatedChecker.CheckAsync(
            http,
            [new InstalledTool("my.tool", "1.0.0")],
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(seen);
        Assert.Equal(
            new Uri("https://api.nuget.org/v3-flatcontainer/my.tool/index.json"),
            seen.RequestUri
        );
        Assert.Equal(HttpMethod.Get, seen.Method);
        Assert.Equal(HttpVersion.Version20, seen.Version);
    }

    [Fact]
    public async Task CheckAsync_sends_all_requests_at_the_same_time()
    {
        const int count = 20;
        var arrived = 0;
        var allArrived = new TaskCompletionSource();
        using var http = App.CreateClient(
            new FakeHandler(
                async (_, ct) =>
                {
                    if (Interlocked.Increment(ref arrived) == count)
                    {
                        allArrived.SetResult();
                    }

                    // Each response waits for every request, so a sequential client never finishes.
                    await allArrived.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("""{"versions":["2.0.0"]}"""),
                    };
                }
            )
        );
        var tools = Enumerable
            .Range(0, count)
            .Select(i => new InstalledTool($"t{i}", "1.0.0"))
            .ToArray();

        var statuses = await OutdatedChecker.CheckAsync(
            http,
            tools,
            TestContext.Current.CancellationToken
        );

        Assert.All(statuses, s => Assert.Equal("2.0.0", s.Latest));
    }

    [Fact]
    public async Task CheckAsync_reports_unknown_when_the_client_times_out()
    {
        using var http = App.CreateClient(
            new FakeHandler(
                async (_, ct) =>
                {
                    await Task.Delay(Timeout.Infinite, ct);
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }
            )
        );
        http.Timeout = TimeSpan.FromMilliseconds(50);

        var statuses = await OutdatedChecker.CheckAsync(
            http,
            [new InstalledTool("slow", "1.0.0")],
            TestContext.Current.CancellationToken
        );

        Assert.Null(Assert.Single(statuses).Latest);
    }

    [Fact]
    public async Task CheckAsync_throws_when_the_caller_cancels()
    {
        using var cts = new CancellationTokenSource();
        using var http = App.CreateClient(
            new FakeHandler(
                async (_, ct) =>
                {
                    await cts.CancelAsync();
                    await Task.Delay(Timeout.Infinite, ct);
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }
            )
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            OutdatedChecker.CheckAsync(http, [new InstalledTool("x", "1.0.0")], cts.Token)
        );
    }

    [Fact]
    public async Task CheckAsync_does_not_hide_unexpected_exceptions()
    {
        using var http = App.CreateClient(
            new FakeHandler((_, _) => throw new InvalidOperationException("bug"))
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OutdatedChecker.CheckAsync(
                http,
                [new InstalledTool("x", "1.0.0")],
                TestContext.Current.CancellationToken
            )
        );
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task CheckAsync_ignores_the_body_of_an_error_response(HttpStatusCode status)
    {
        using var http = App.CreateClient(
            new FakeHandler(
                (_, _) =>
                    Task.FromResult(
                        new HttpResponseMessage(status)
                        {
                            Content = new StringContent("""{"versions":["9.0.0"]}"""),
                        }
                    )
            )
        );

        var statuses = await OutdatedChecker.CheckAsync(
            http,
            [new InstalledTool("x", "1.0.0")],
            TestContext.Current.CancellationToken
        );

        Assert.Null(Assert.Single(statuses).Latest);
    }

    [Fact]
    public async Task CheckAsync_rejects_null_arguments()
    {
        using var http = App.CreateClient(
            FakeHandler.FromIndexes(new Dictionary<string, string>())
        );
        Assert.Equal(
            "http",
            (
                await Assert.ThrowsAsync<ArgumentNullException>(() =>
                    OutdatedChecker.CheckAsync(null!, [], TestContext.Current.CancellationToken)
                )
            ).ParamName
        );
        Assert.Equal(
            "tools",
            (
                await Assert.ThrowsAsync<ArgumentNullException>(() =>
                    OutdatedChecker.CheckAsync(http, null!, TestContext.Current.CancellationToken)
                )
            ).ParamName
        );
    }

    [Theory]
    [InlineData("1.0.0", "1.0.1", true)]
    [InlineData("1.0.1", "1.0.0", false)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("1.0.0", "1.0.0+meta", false)]
    [InlineData("1.0.0", null, false)]
    public void ToolStatus_IsOutdated(string installed, string? latest, bool expected)
    {
        var status = new ToolStatus("x", installed, latest);
        Assert.Equal(expected, status.IsOutdated);
        Assert.Equal(latest is null, status.IsUnknown);
    }
}
