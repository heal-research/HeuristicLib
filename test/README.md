# Test suite guide

## Where new tests go

- `HeuristicLib.Tests`: fast unit tests for types, operators, algorithms and invariants of the core assembly.
- `HeuristicLib.Tests.Experimental`: fast unit tests for the experimental assembly.
- `HeuristicLib.Tests.Scenarios`: composed workflows, execution composition, data-backed checks and integration across the main, experimental and integration libraries.
- `HeuristicLib.Tests.ApiUsageSpecs`: executable specs of intended public API usage.
- `HeuristicLib.Tests.Docs`: executable examples imported into the published documentation.

A unit test covers one local behavior with small in-memory setup, focused assertions and quick deterministic execution. A scenario exercises several subsystems, realistic data or external integration and may be slow. When both views matter, keep the invariant in a unit test and add one representative end-to-end check to `HeuristicLib.Tests.Scenarios`.

## API usage specs

Choose `HeuristicLib.Tests.ApiUsageSpecs` when the test's main value is showing intended public API usage. A spec:

- covers one user story and one usage flow, and may contain only a few assertions;
- keeps setup, locals and intermediate values that show the flow, even if they look unused;
- prefers realistic names and explicit setup over compressed helpers;
- may keep current-state and desired-state specs side by side when that clarifies a refactoring;
- leaves edge cases and invariants to the unit test projects.

## Examples published in the guides

`HeuristicLib.Tests.Docs` owns walkthroughs whose named C# regions VitePress includes with `<<< path/to/Example.cs#region-name{csharp}`. Organize sources by guide topic, such as `Extending`, and keep test attributes and assertions outside the displayed regions. Use named regions, not line numbers. Keep one executable source per published example; add an API usage spec only for an additional contract.

The suite references only the core library and the test framework's global imports. Examples declare their own imports, use public consumer APIs and add other library dependencies only when needed. Only imported source is validated: the suite compiles and runs it, and the documentation build checks the imported paths and region names. A separate fenced code block is not validated.

## Writing tests

- **Test each rule where it is implemented.** Put the full table in the owning type's tests. For a caller that forwards the input, choose representative cases that exercise the forwarding. Give derived types cases for their own behavior.
- **Choose values from the contract.** Identify the input classes, then choose one useful interior value, each boundary and its immediate neighbors. Include NaN and infinities for floating-point settings where they have defined behavior. Use the core test project's `Boundaries` constants for the unit interval.
- **Use an independent expected result.** Prefer a closed form or a cited reference value, then an invariant or a relation between inputs. A differential test can compare an explicit composition with the implicit path. Finite differences can verify a gradient.
- **Assert the observable effect.** Use run results, counters, diagnostics and seeded runs. Check reference identity when the contract depends on it, as resolution, sharing and substitution do. Use behavioral checks for configured settings and equality checks for the library's structural contracts.
- **Give failures useful names.** Use Shouldly assertions. Use a fact for one case and a theory for cases that share the same setup and check. Give theory rows names or arguments that identify the rule they exercise.
- **Choose a test that can catch a concrete defect.** Consider whether the test would fail for an inclusive comparison where the contract is exclusive, a missing special-value branch, or swapped arguments.
- **Use the narrowest mechanism that expresses the check.** Prefer compile-time language checks, `typeof`, `IsAssignableTo` or Roslyn source inspection. When reflection expresses the requirement most clearly, record the reason in the test.
- **Make randomness reproducible.** Use a stub for an exact draw, a fixed seed for a run, and reproducible seeds for property tests. Describe the behavioral coverage in reviews.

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
dotnet stryker --disable-bail --mutate "**/Encodings/RealVectors/RealVector.cs"
```

Use the `killedBy` entries in the ignored `StrykerOutput` report to see which cases caught each mutation. Preserve a case or add a replacement when it alone catches a mutation. Then run the focused tests on the final version and use the validation order below.

## Validation order

Use the narrowest scope that gives confidence:

1. Focused `HeuristicLib.Tests` filters during implementation.
2. The complete `HeuristicLib.Tests` project after meaningful core changes.
3. `HeuristicLib.Tests.ApiUsageSpecs` for public API, authoring or usage changes.
4. `HeuristicLib.Tests.Docs` and `npm run docs:build` for changes to published examples.
5. `HeuristicLib.Tests.Experimental` for experimental changes or affected consumers.
6. `HeuristicLib.Tests.Scenarios` for broad workflow validation or near completion; these runs are slow.
7. The complete solution test suite for final validation of substantial cross-project changes.
