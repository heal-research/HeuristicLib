# Package consumer checks

The Test NuGet packages job packs the solution and checks these three standalone consumers against the local packages. All consumers treat warnings as errors.

- `CoreOnly` references only `HEAL.HeuristicLib`, declares its parameters by hand and runs the JSON roundtrip in `Roundtrip.cs`. It also compiles `Budget` with an undeclared setting to check that the core package leaves the analyzers disabled.
- `WithAnalyzers` adds `HEAL.HeuristicLib.Analyzers` with `PrivateAssets="all"`, generates its parameters from `[Parameter]` and runs the same roundtrip. It also generates an XML documentation file, so a missing comment on a generated member would fail its build.
- `Violations` breaks the analyzer rules on purpose. `check-violations.sh` builds it and compares the errors with the rule each line names in its comment.

NuGet reuses an earlier pack of the same version. Clear the generated `artifacts/package-consumer/packages` cache before repeating the checks. Run these commands from the repository root.

```bash
dotnet pack --configuration Release -p:Version=0.0.0-local --output artifacts/package-consumer/feed
dotnet run --project test/Fixtures/PackageConsumer/CoreOnly
dotnet run --project test/Fixtures/PackageConsumer/WithAnalyzers
bash test/Fixtures/PackageConsumer/check-violations.sh
```
