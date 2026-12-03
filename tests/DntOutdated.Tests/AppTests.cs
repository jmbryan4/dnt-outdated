using System.Text;

namespace DntOutdated.Tests;

public sealed class AppTests : IDisposable
{
    private readonly string _store = Directory.CreateTempSubdirectory("dnt-outdated-").FullName;

    public void Dispose() => Directory.Delete(_store, recursive: true);

    [Fact]
    public async Task RunAsync_prints_outdated_and_unknown_tools()
    {
        Directory.CreateDirectory(Path.Combine(_store, "a", "1.0.0"));
        Directory.CreateDirectory(Path.Combine(_store, "b", "2.0.0-beta.1"));
        Directory.CreateDirectory(Path.Combine(_store, "c", "3.0.0"));
        Directory.CreateDirectory(Path.Combine(_store, "d", "4.0.0"));
        var handler = FakeHandler.FromIndexes(
            new Dictionary<string, string>
            {
                ["a"] = """{"versions":["1.0.0","1.1.0","2.0.0-rc.1"]}""",
                ["b"] = """{"versions":["1.0.0","2.0.0-beta.1","2.0.0-beta.2"]}""",
                ["d"] = """{"versions":["3.0.0","4.0.0"]}""",
            }
        );
        using var stdout = new MemoryStream();
        using var stderr = new StringWriter();

        var exitCode = await App.RunAsync(
            _store,
            handler,
            stdout,
            stderr,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(0, exitCode);
        Assert.Equal("", stderr.ToString());
        Assert.Equal(
            "Package Id  Installed     Latest\n"
                + "a           1.0.0         1.1.0\n"
                + "b           2.0.0-beta.1  2.0.0-beta.2\n"
                + "c           3.0.0         ?\n",
            Encoding.UTF8.GetString(stdout.ToArray())
        );
    }

    [Fact]
    public async Task RunAsync_fails_when_the_store_is_missing()
    {
        var missing = Path.Combine(_store, "nope");
        using var stdout = new MemoryStream();
        using var stderr = new StringWriter();

        var exitCode = await App.RunAsync(
            missing,
            FakeHandler.FromIndexes(new Dictionary<string, string>()),
            stdout,
            stderr,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(1, exitCode);
        Assert.Equal($"No global tool store at {missing}{Environment.NewLine}", stderr.ToString());
        Assert.Equal(0, stdout.Length);
    }

    [Fact]
    public async Task RunAsync_rejects_null_arguments()
    {
        using var handler = FakeHandler.FromIndexes(new Dictionary<string, string>());
        using var stdout = new MemoryStream();
        using var stderr = new StringWriter();
        var missing = Path.Combine(_store, "nope");
        Assert.Equal(
            "handler",
            (
                await Assert.ThrowsAsync<ArgumentNullException>(() =>
                    App.RunAsync(
                        missing,
                        null!,
                        stdout,
                        stderr,
                        TestContext.Current.CancellationToken
                    )
                )
            ).ParamName
        );
        Assert.Equal(
            "stdout",
            (
                await Assert.ThrowsAsync<ArgumentNullException>(() =>
                    App.RunAsync(
                        _store,
                        handler,
                        null!,
                        stderr,
                        TestContext.Current.CancellationToken
                    )
                )
            ).ParamName
        );
        Assert.Equal(
            "stderr",
            (
                await Assert.ThrowsAsync<ArgumentNullException>(() =>
                    App.RunAsync(
                        _store,
                        handler,
                        stdout,
                        null!,
                        TestContext.Current.CancellationToken
                    )
                )
            ).ParamName
        );
    }

    [Fact]
    public void CreateClient_targets_nuget_org_over_HTTP2_with_a_timeout()
    {
        using var http = App.CreateClient(
            FakeHandler.FromIndexes(new Dictionary<string, string>())
        );
        Assert.Equal(new Uri("https://api.nuget.org/v3-flatcontainer/"), http.BaseAddress);
        Assert.Equal(System.Net.HttpVersion.Version20, http.DefaultRequestVersion);
        Assert.Equal(TimeSpan.FromSeconds(15), http.Timeout);
    }

    [Fact]
    public void CreateHandler_allows_more_than_one_HTTP2_connection()
    {
        using var handler = App.CreateHandler();
        Assert.True(handler.EnableMultipleHttp2Connections);
    }
}
