# Test suite guide

## Where new tests go

- `HeuristicLib.Tests`: fast unit tests for types, operators, algorithms and invariants of the core assembly.
- `HeuristicLib.Tests.Packaging`: explicit tests that pack the solution and consume the NuGet packages.
- `Fixtures/PackageConsumer`: standalone projects outside the solution that the packaging tests build and run against the local packages.
- `Fixtures/ConfigurationConsumer`: fixtures compiled with the opt-in parameter generator in a separate assembly for the core discovery and construction tests.
- `HeuristicLib.Tests.Experimental`: fast unit tests for the experimental assembly.
- `HeuristicLib.Tests.Scenarios`: composed workflows, execution composition, data-backed checks and integration across the main, experimental and integration libraries.
- `HeuristicLib.Tests.ApiUsageSpecs`: executable specs of intended public API usage.
- `HeuristicLib.Tests.Docs`: executable examples imported into the published documentation.
- `HeuristicLib.Tests.Benchmarks`: tests of the program that compares benchmarks. Most use invented times.

A unit test covers one local behavior with small in-memory setup, focused assertions and quick deterministic execution. A scenario exercises several subsystems, realistic data or external integration and may be slow. When both views matter, keep the invariant in a unit test and add one representative end-to-end check to `HeuristicLib.Tests.Scenarios`.

## API usage specs

Choose `HeuristicLib.Tests.ApiUsageSpecs` when the test's main value is showing intended public API usage. A spec:

- covers one user story and one usage flow, and may contain only a few assertions;
- keeps setup, locals and intermediate values that show the flow, even if they look unused;
- prefers realistic names and explicit setup over compressed helpers;
- may keep current-state and desired-state specs side by side when that clarifies a refactoring;
- leaves edge cases and invariants to the unit test projects.

## Package tests

`HeuristicLib.Tests.Packaging` packs the solution, so its tests are explicit: solution and IDE runs report them as skipped and do not pack. Run them with `--explicit only`, as the Test NuGet packages job does:

```console
dotnet test --project test/HeuristicLib.Tests.Packaging/HeuristicLib.Tests.Packaging.csproj --configuration Release --explicit only
```

Mark every test of this suite with `Explicit = true`, and pack through `LocalPackages`, which packs when the first test asks for it. xUnit creates class fixtures even when it skips all explicit tests, so packing in a fixture constructor or `InitializeAsync` would slow down every solution run. The [package consumer README](Fixtures/PackageConsumer/README.md) describes the consumers and the generated files.

## Benchmark runner tests

The `SessionTests` of `HeuristicLib.Tests.Benchmarks` build and compare small programs in a temporary Git repository. They are explicit, because they take one to two minutes. Run them after a change to the runner:

```console
dotnet test --project test/HeuristicLib.Tests.Benchmarks/HeuristicLib.Tests.Benchmarks.csproj --configuration Release --explicit only
```

The workloads have no tests. The dry run in CI runs each of them.

## Examples published in the guides

`HeuristicLib.Tests.Docs` owns walkthroughs whose named C# regions VitePress includes with `<<< path/to/Example.cs#region-name{csharp}`. Organize sources by guide topic, such as `Extending`, and keep test attributes and assertions outside the displayed regions. Use named regions, not line numbers. Keep one executable source per published example; add an API usage spec only for an additional contract.

The suite references the core library, the Experimental library for examples that use it, and the test framework's global imports. Examples declare their own imports, use public consumer APIs and add other library dependencies only when needed. Only imported source is validated: the suite compiles and runs it, and the documentation build checks the imported paths and region names. A separate fenced code block is not validated.

## Writing tests

- **Test each rule where it is implemented.** Put the full table in the owning type's tests. For a caller that forwards the input, choose representative cases that exercise the forwarding. Give derived types cases for their own behavior.
- **Choose values from the contract.** Identify the input classes, then choose one useful interior value, each boundary and its immediate neighbors. Include NaN and infinities for floating-point settings where they have defined behavior. Use the core test project's `Boundaries` constants for the unit interval.
  - Write the partition in a one-line comment above a numeric theory, such as `// rate: never for NaN or rate <= 0; Bernoulli(rate) for 0 < rate < 1; always for rate >= 1`. If the documentation does not say which class an input belongs to, document the behavior or ask before writing the test.
  - A boundary neighbor is the adjacent representable value: `Math.BitDecrement` and `Math.BitIncrement` for doubles, one less and one more for integers. A fixed offset such as `1e-9` cannot tell `<` from `<=`.
  - Add `-0.0` where the sign of zero matters, `double.MaxValue` or `double.Epsilon` where the arithmetic could overflow or underflow, and `int.MinValue` and `int.MaxValue` where integer arithmetic could overflow.
  - Leave out a second interior value of the same class, and several out-of-range values of the same class.
  - For lengths, cover 0, 1 and 2. For broadcasting, cover equal lengths, one or both sides scalar, mismatched lengths and empty against scalar.
- **Use an independent expected result.** Prefer a closed form or a cited reference value, then an invariant or a relation between inputs. A differential test can compare an explicit composition with the implicit path. Finite differences can verify a gradient.
- **Assert the observable effect.** Use run results, counters, diagnostics and seeded runs. Check reference identity when the contract depends on it, as resolution, sharing and substitution do. Use behavioral checks for configured settings and equality checks for the library's structural contracts.
- **Give failures useful names.** Use Shouldly assertions. Use a fact for one case and a theory for cases that share the same setup and check. Give theory rows names or arguments that identify the rule they exercise.
- **Choose a test that can catch a concrete defect.** Consider whether the test would fail for an inclusive comparison where the contract is exclusive, a missing special-value branch, or swapped arguments.
- **Use the narrowest mechanism that expresses the check.** Prefer compile-time language checks, `typeof`, `IsAssignableTo` or Roslyn source inspection. When reflection expresses the requirement most clearly, record the reason in the test.
- **Make randomness reproducible.** Use a stub for an exact draw, a fixed seed for a run, and reproducible seeds for property tests. Describe the behavioral coverage in reviews.
  - Where a draw is compared with a setting, stub a draw equal to the setting and one just below it. Frequency checks belong only to the owner's tests and need a fixed seed and a stated tolerance.
  - In CsCheck generators for doubles, mix in the special values through `Gen.Frequency` and `Gen.OneOfConst`. Keep the default iteration count or lower, and when fixing a failure, keep the printed seed as a regression case.
- **Leave language and runtime behavior to their own tests.** Do not test record equality, hash set membership or dictionary lookups that follow from a type's equality. Keep a `ToString` test only when the format is documented or parsed back.
- **Exempt, do not weaken, a failing contract fact.** When an implementation fails a fact of a shared contract fixture, add it to the fixture's `FactExemptions` with the observed failure as the reason. Mark a suspected defect as a possible production defect and track it in an issue, and state an applicability limit as such.

### Before adding a case

- Which existing test owns this behavior?
- Which defect would this case catch?
- How was the expected result derived independently?
- Which boundary or input class does the case cover?

### Comparing replacement tests

Use the pinned Stryker tool to check that a test consolidation preserves mutation coverage when a comparison is practical. Run the old and replacement tests together, with mutation scoped to the production files they exercise.

```powershell
dotnet tool restore
Set-Location test/HeuristicLib.Tests
dotnet stryker --disable-bail --mutate "**/RealVectors/RealVector.cs"
```

Use the `killedBy` entries in the ignored `StrykerOutput` report to see which cases caught each mutation. Preserve a case or add a replacement when it alone catches a mutation. Then run the focused tests on the final version and use the validation order below.

## Validation order

Use the narrowest scope that gives confidence:

1. Focused `HeuristicLib.Tests` filters during implementation.
2. The complete `HeuristicLib.Tests` project after meaningful core changes.
3. `HeuristicLib.Tests.ApiUsageSpecs` for public API, authoring or usage changes.
4. `HeuristicLib.Tests.Docs` and `npm run docs:build` for changes to published examples.
5. `uv run pytest` in `python-samples` for changes to the Python interop, public APIs that the Python samples call, the Python samples or the Python code of the documentation.
6. `HeuristicLib.Tests.Experimental` for experimental changes or affected consumers.
7. `HeuristicLib.Tests.Scenarios` for broad workflow validation or near completion; these runs are slow.
8. `HeuristicLib.Tests.Packaging` with `--explicit only` for changes to package contents, packaging settings, the analyzers package or the package consumers.
9. `HeuristicLib.Tests.Benchmarks`, also with `--explicit only`, for changes to the benchmark runner.
10. The complete solution test suite for final validation of substantial cross-project changes. It skips the explicit tests.
