namespace DntOutdated.Tests;

public sealed class ToolStoreTests
{
    private static readonly Gen<string> Id = Gen.String[Gen.Char["abc-12"], 1, 6]
        .Select(s => "t" + s);

    private static readonly Gen<(string Id, string[] Versions)[]> Store = Gen.Select(
            Id,
            Gens.Version.Select(v => v.ToLowerInvariant()).Array[0, 4],
            (id, versions) => (id, versions.Distinct(StringComparer.OrdinalIgnoreCase).ToArray())
        )
        .Array[0, 6]
        .Select(tools => tools.DistinctBy(t => t.id, StringComparer.OrdinalIgnoreCase).ToArray());

    [Fact]
    public void Read_returns_each_tool_with_its_highest_version() =>
        Store.Sample(
            store =>
            {
                var root = Directory.CreateTempSubdirectory("dnt-outdated-").FullName;
                try
                {
                    Directory.CreateDirectory(Path.Combine(root, ".stage", "x", "1.0.0"));
                    Directory.CreateDirectory(Path.Combine(root, ".locks"));
                    File.WriteAllText(Path.Combine(root, "stray-file"), "");
                    foreach (var (id, versions) in store)
                    {
                        Directory.CreateDirectory(Path.Combine(root, id, ".tmp"));
                        File.WriteAllText(Path.Combine(root, id, "99.0.0"), "");
                        foreach (var version in versions)
                        {
                            Directory.CreateDirectory(Path.Combine(root, id, version, id, version));
                        }
                    }

                    var actual = ToolStore
                        .Read(root)
                        .OrderBy(t => t.Id, StringComparer.Ordinal)
                        .ToArray();
                    var expected = store
                        .Where(t => t.Versions.Length > 0)
                        .OrderBy(t => t.Id, StringComparer.Ordinal)
                        .Select(t =>
                            (t.Id, Version: Gens.ExpectedLatest(t.Versions, allowPrerelease: true)!)
                        )
                        .ToArray();

                    return actual.Length == expected.Length
                        && actual
                            .Zip(expected)
                            .All(p =>
                                p.First.Id == p.Second.Id
                                && Gens.SameVersion(p.First.Version, p.Second.Version)
                            );
                }
                finally
                {
                    Directory.Delete(root, recursive: true);
                }
            },
            iter: 200
        );

    [Fact]
    public void Read_lowercases_ids()
    {
        var root = Directory.CreateTempSubdirectory("dnt-outdated-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "My.Tool", "1.2.3"));
            Assert.Equal([new InstalledTool("my.tool", "1.2.3")], ToolStore.Read(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DefaultPath_uses_DOTNET_CLI_HOME_when_set()
    {
        var previous = Environment.GetEnvironmentVariable("DOTNET_CLI_HOME");
        try
        {
            Environment.SetEnvironmentVariable("DOTNET_CLI_HOME", "/custom/home");
            Assert.Equal(
                Path.Combine("/custom/home", ".dotnet", "tools", ".store"),
                ToolStore.DefaultPath()
            );

            Environment.SetEnvironmentVariable("DOTNET_CLI_HOME", "");
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Assert.Equal(
                Path.Combine(profile, ".dotnet", "tools", ".store"),
                ToolStore.DefaultPath()
            );
        }
        finally
        {
            Environment.SetEnvironmentVariable("DOTNET_CLI_HOME", previous);
        }
    }
}
