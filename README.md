# dnt-outdated

[![Mutation testing badge](https://img.shields.io/endpoint?style=flat&url=https%3A%2F%2Fbadge-api.stryker-mutator.io%2Fgithub.com%2Fjmbryan4%2Fdnt-outdated%2Fmain)](https://dashboard.stryker-mutator.io/reports/github.com/jmbryan4/dnt-outdated/main)

`dnt-outdated` shows the .NET global tools that have a newer version on nuget.org.

It is a Native AOT binary with no NuGet dependencies. It reads the tool store directly and sends all version queries at the same time, so a check takes about as long as one network round trip.

## Install

```sh
dotnet tool install -g dnt-outdated
```

## Use

```sh
dnt-outdated
```

```text
Package Id       Installed  Latest
codealta         4.4.1      4.5.4
corvus.json.cli  5.8.12     5.8.13
powershell       7.6.10     7.7.0
```

If all tools are current, the output is `All N global tools are up to date.`

To update a tool, run `dotnet tool update -g <id>`.

## How it works

1. The tool reads `~/.dotnet/tools/.store/<id>/<version>/`. If `DOTNET_CLI_HOME` is set, the tool uses that folder in place of your home folder. The tool does not start the `dotnet` CLI.
2. For each tool, it sends one request to the nuget.org flat container API (`/v3-flatcontainer/<id>/index.json`). All requests share one HTTP/2 connection.
3. It finds the highest version with the NuGet version order. If the installed version is a prerelease, it compares with prereleases too. If not, it compares with stable versions only.

## Limits

- The tool queries only nuget.org. If a tool comes from a different feed, the `Latest` column shows `?`.
- The flat container list includes unlisted versions.
- Exit code 0 means that the check ran. Exit code 1 means that the tool store does not exist.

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
