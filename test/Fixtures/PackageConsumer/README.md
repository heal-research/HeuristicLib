# Package consumer checks

These projects reference local NuGet packages. CI builds, packs and runs them outside the solution in the build job. All of them treat warnings as errors.

- `CoreOnly` references only `HEAL.HeuristicLib`, declares its parameters by hand and runs the JSON roundtrip in `Roundtrip.cs`.
- `WithAnalyzers` adds `HEAL.HeuristicLib.Analyzers` with `PrivateAssets="all"`, generates its parameters from `[Parameter]` and runs the same roundtrip.
- `ForgottenSetting` must fail to build with `HLib0004` for `Limit`. `CoreOnly` compiles the same record without a diagnostic.

NuGet reuses an earlier pack of the same version. Clear the generated `artifacts/package-consumer/packages` cache before repeating the checks. Run these commands from the repository root.

```bash
dotnet build --configuration Release
dotnet pack --configuration Release --no-build -p:Version=0.0.0-local --output artifacts/package-consumer/feed
dotnet run --project test/Fixtures/PackageConsumer/CoreOnly
dotnet run --project test/Fixtures/PackageConsumer/WithAnalyzers
dotnet build test/Fixtures/PackageConsumer/ForgottenSetting
```
