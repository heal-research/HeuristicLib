# Start contributing

Start here to change the library, tests or documentation. To add a component to your own application, use the [extension guide](/extend/).

| What you are changing        | Where to start                                                                |
| ---------------------------- | ----------------------------------------------------------------------------- |
| A walkthrough or figure      | [Writing documentation](/contributing/writing-documentation)                  |
| An operator or algorithm     | [Operator implementation](/contributing/architecture/operator-implementation) |
| Execution or state ownership | [Architecture overview](/contributing/architecture/)                          |
| A public API or design       | [Developer guidelines](/contributing/developer-guidelines)                    |
| The speed of the library     | [Compare performance](/contributing/performance-comparison)                   |

## Set up

You need the .NET SDK that `global.json` selects and, for the documentation, Node.js. Then restore and build:

```console
dotnet restore
dotnet build --configuration Release --no-restore
```

`npm ci` installs the documentation tools, and `npm run docs:dev` serves the site locally.

## Find your way

| Folder                           | Holds                                                                  |
| -------------------------------- | ---------------------------------------------------------------------- |
| `src/HeuristicLib`               | The core package: contracts, algorithms, operators and representations |
| `src/HeuristicLib.Experimental`  | Experimental problems, workflows and features                          |
| `src/HeuristicLib.PythonInterop` | The Python integration                                                 |
| `test`                           | Unit, scenario, API usage, documentation and packaging suites          |
| `benchmarks`                     | Workloads and the program that compares their speed with a revision    |
| `analyzers`                      | Roslyn analyzers for the repository's API rules                        |
| `docs`                           | This site                                                              |
| `python-samples`                 | Python demonstrations with their own environment and validation        |
| `samples`                        | Runnable C# applications                                               |

## Plan the change

Planned work and design decisions live in [GitHub Issues](https://github.com/heal-research/HeuristicLib/issues). Check the related issues before you start, and discuss a change to a public type, a contract or a mechanism before you implement it. [Developer guidelines](/contributing/developer-guidelines) § 2.1 describes how to present a design.

## Validate it

Run the narrowest tests that give confidence, then widen. The [test suite guide](https://github.com/heal-research/HeuristicLib/blob/main/test/README.md) says where a test goes and in which order to run the suites.

```console
dotnet test --project test/HeuristicLib.Tests/HeuristicLib.Tests.csproj --configuration Release --no-restore
dotnet format whitespace ./HEAL.HeuristicLib.slnx --verify-no-changes --no-restore
```

For changes to NuGet packages or analyzers, run the package tests explicitly. Ordinary solution runs skip them.

```console
dotnet test --project test/HeuristicLib.Tests.Packaging/HeuristicLib.Tests.Packaging.csproj --configuration Release --explicit only
```

For a documentation change, run `npm run docs:build` and the documentation tests. [Writing documentation](/contributing/writing-documentation) covers the rest.

## Commit

Write each commit message as one imperative line of at most 72 characters, such as `Forward root executor controls`.

## Release

A maintainer releases by tagging a commit on `main` with its version and pushing the tag:

```console
git tag v0.2.0-alpha.1 <commit>
git push origin v0.2.0-alpha.1
```

The tag is the only source of the package version. CI builds and tests the tagged commit, publishes the NuGet packages, deploys this site from the same commit, with the version shown in its navigation, and creates a GitHub release. A tag that is not on `main`, or that is not the highest `v*` tag, fails before anything is published. If a release fails partway, rerun it. Packages already on NuGet are skipped. Builds without a release tag are versioned `0.0.0-dev`, and their site shows `dev`.

## Read further

| Page                                                       | Use it for                                                      |
| ---------------------------------------------------------- | --------------------------------------------------------------- |
| [Design goals](/contributing/design-goals)                 | Durable product and architecture principles                     |
| [Requirements](/contributing/requirements)                 | Supported capabilities and package boundaries                   |
| [Developer guidelines](/contributing/developer-guidelines) | Implementation rules, public API conventions and design changes |
| [Architecture overview](/contributing/architecture/)       | How the parts of the library fit together                       |
