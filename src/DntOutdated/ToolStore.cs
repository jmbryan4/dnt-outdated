namespace DntOutdated;

internal readonly record struct InstalledTool(string Id, string Version);

internal static class ToolStore
{
    public static string DefaultPath()
    {
        var cliHome = Environment.GetEnvironmentVariable("DOTNET_CLI_HOME");
        var home = string.IsNullOrEmpty(cliHome)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : cliHome;
        return Path.Combine(home, ".dotnet", "tools", ".store");
    }

    /// <summary>Reads .store/&lt;id&gt;/&lt;version&gt;/ folders, so the dotnet CLI never starts.</summary>
    public static IReadOnlyList<InstalledTool> Read(string storePath)
    {
        var tools = new List<InstalledTool>();
        foreach (var idPath in Directory.EnumerateDirectories(storePath))
        {
            var id = Path.GetFileName(idPath);
            if (id.StartsWith('.'))
            {
                continue;
            }

            string? best = null;
            foreach (var versionPath in Directory.EnumerateDirectories(idPath))
            {
                var version = Path.GetFileName(versionPath);

                // Stryker disable once Equality : two folders with equal versions are interchangeable.
                if (!version.StartsWith('.') && (best is null || SemVer.Compare(version, best) > 0))
                {
                    best = version;
                }
            }

            if (best is not null)
            {
                tools.Add(new InstalledTool(id.ToLowerInvariant(), best));
            }
        }

        return tools;
    }
}
