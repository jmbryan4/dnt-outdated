# dnt-outdated

[![Mutation testing badge](https://img.shields.io/endpoint?style=flat&url=https%3A%2F%2Fbadge-api.stryker-mutator.io%2Fgithub.com%2Fjmbryan4%2Fdnt-outdated%2Fmain)](https://dashboard.stryker-mutator.io/reports/github.com/jmbryan4/dnt-outdated/main)

`dnt-outdated` shows installed .NET global tools that have a newer version on nuget.org.

<!-- VIDEO: delete this line, then drag dnt-outdated-demo-10s.mp4 here in the GitHub web editor. -->

```console
$ dnt-outdated
Package Id       Installed  Latest
example.tool     4.4.1      4.5.4
```

## Why use it

- **It is fast.** A check of 31 tools takes about 0.3 s. The process starts in about 15 ms.
- **It is small.** The tool is one Native AOT binary of about 5 MB. It uses less than 20 MB of memory.
- **It has no dependencies.** The tool uses no NuGet packages and does not start the `dotnet` CLI.
- **It only reads.** The tool reads the tool store and sends GET requests to nuget.org. It does not change, install, or update a tool.
- **It needs no configuration.** There are no arguments, no prompts, no colors, and no configuration file.
- **Its output is stable.** A script or an AI agent can read the output without a special parser. See [Use in scripts and agents](#use-in-scripts-and-agents).
- **Its version order is correct.** Property tests compare the order with NuGet.Versioning, and mutation tests examine the test suite.

The numbers are from an Apple M3 Pro with a 20 ms round trip to nuget.org. Almost all of the time is the network.

## Install

The package is not on nuget.org yet. Build it from source and install it:

```sh
git clone https://github.com/jmbryan4/dnt-outdated.git
cd dnt-outdated
dotnet pack src/DntOutdated -c Release --use-current-runtime -o artifacts/pkg
dotnet pack src/DntOutdated -c Release -o artifacts/pkg
dotnet tool install -g dnt-outdated --source ./artifacts/pkg --source https://api.nuget.org/v3/index.json
```

You must have the .NET 10 SDK or later and the [Native AOT prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites) for your OS.

| Platform | Package |
|---|---|
| macOS arm64, Linux x64, Linux arm64, Windows x64, Windows arm64 | Native AOT binary |
| All other platforms | Managed fallback, which uses the .NET 10 runtime |

## Use

```sh
dnt-outdated
```

To update a tool, run `dotnet tool update -g <id>`.

## Use in scripts and agents

The command has no arguments and reads no input. It runs one time and stops.

### Output

The report goes to stdout as UTF-8 text with `\n` line ends. Errors go to stderr.

| Condition | stdout | Exit code |
|---|---|---|
| One or more tools are outdated or unknown | A header line, then one line for each tool | 0 |
| All tools are current | `All N global tools are up to date.` | 0 |
| The tool store is empty | `No global tools are installed.` | 0 |
| The tool store does not exist | Nothing. stderr shows `No global tool store at <path>` | 1 |
| An unexpected error occurs, for example no read permission on the tool store | Nothing. stderr shows the error | Not 0 or 1 |

The table has these properties:

- The first line is the header `Package Id`, `Installed`, `Latest`.
- Each subsequent line has three fields with two or more spaces between them. A field contains no spaces.
- The lines are in ordinal order by package id. Package ids are in lowercase.
- `Latest` is `?` when the tool could not get the version from nuget.org. The cause can be a private feed, a network error, or a timeout of 15 seconds.
- The table shows only tools that are outdated or unknown.

Exit code 0 means that the check ran. It does not mean that all tools are current.

### Examples

List the ids of the outdated tools:

```sh
dnt-outdated | awk 'NR > 1 && $3 != "?" { print $1 }'
```

Update all outdated tools:

```sh
dnt-outdated | awk 'NR > 1 && $3 != "?" { print $1 }' | xargs -n 1 dotnet tool update -g
```

Use a different tool store:

```sh
DOTNET_CLI_HOME=/path/to/home dnt-outdated
```

## How it works

1. The tool reads `~/.dotnet/tools/.store/<id>/<version>/`. If `DOTNET_CLI_HOME` is set, the tool uses that folder in place of your home folder.
2. For each tool, it sends one request to the nuget.org flat container API (`/v3-flatcontainer/<id>/index.json`). It sends all requests at the same time on one HTTP/2 connection.
3. It finds the highest version with the NuGet version order. If the installed version is a prerelease, it compares with prereleases too. If not, it compares with stable versions only.

## Limits

- The tool queries only nuget.org. If a tool comes from a different feed, the `Latest` column shows `?`.
- The flat container list includes unlisted versions.
- The tool examines global tools only. It does not examine local tools from a tool manifest.

## Build and test

```sh
dotnet test
dotnet tool restore
dotnet stryker
```

The tests use [CsCheck](https://github.com/AnthonyLloyd/CsCheck) property tests, with NuGet.Versioning as the reference for the version order. Stryker.NET does the mutation testing.

## Pack

Native AOT compiles only for the OS that runs the build. Pack each RID on a matching OS, then pack the pointer package:

```sh
dotnet pack src/DntOutdated -c Release -r osx-arm64 -o artifacts/pkg
dotnet pack src/DntOutdated -c Release -r any -p:PublishAot=false -o artifacts/pkg
dotnet pack src/DntOutdated -c Release -o artifacts/pkg
```

Push the RID packages before the pointer package.

## Release

Push a tag such as `v0.1.1`. The `Release` workflow then does these steps:

1. It runs the tests and builds all packages with the version from the tag.
2. It makes a build provenance attestation for each package.
3. It publishes to nuget.org with [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing). The repo has no long-lived API key.
4. It makes a GitHub release with the packages.

To verify a package from a GitHub release:

```sh
gh attestation verify dnt-outdated.0.1.1.nupkg -R jmbryan4/dnt-outdated
```

nuget.org adds a repository signature to each package, so a package from nuget.org has a different hash.

## License

MIT
