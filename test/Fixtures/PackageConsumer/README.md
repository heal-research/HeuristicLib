# Package consumer checks

`HeuristicLib.Tests.Packaging` packs the solution and checks these four standalone consumers against the local packages. All consumers treat warnings as errors.

- `CoreOnly` references only `HEAL.HeuristicLib`, declares its parameters by hand and runs the JSON roundtrip in `Roundtrip.cs`. It also compiles `Budget` with an undeclared setting to check that the core package leaves the analyzers disabled.
- `WithAnalyzers` adds `HEAL.HeuristicLib.Analyzers` with `PrivateAssets="all"`, generates its parameters from `[Parameter]` and runs the same roundtrip. It also generates an XML documentation file, so a missing comment on a generated member would fail its build.
- `ImageProgram` references only `HEAL.HeuristicLib.Worker` and offers a problem, as the author of an image does. The test runs its `describe` command.
- `Violations` breaks the analyzer rules on purpose. The test builds it and compares all reported errors and warnings with the rule each line names in its comment, so a missing or an additional diagnostic fails.

Run the checks from the repository root:

```console
dotnet test --project test/HeuristicLib.Tests.Packaging/HeuristicLib.Tests.Packaging.csproj --configuration Release --explicit only
```

Each run packs a new version, such as `0.0.0-test.20260131120000`, and passes it to the consumers as `HeuristicLibVersion`. HeuristicLib packages come only from the local feed. The run replaces the output of the previous run in `artifacts/package-tests` and leaves other local packages and the build output of the checkout alone. Do not start two runs in the same checkout at the same time.

- `feed`: the packages under test.
- `packages`: the NuGet package folder of the consumers.
- `build`: the build output of the pack.

A failed test prints the complete log of its command. To repeat a single consumer against the last pack, pass the version from the file names in `feed`:

```console
dotnet build test/Fixtures/PackageConsumer/Violations -p:HeuristicLibVersion=<version>
```
