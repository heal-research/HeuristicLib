# Implementation checklist

[Overview](README.md) · [Acceptance scenarios](acceptance.md) · [Performance reference](performance.md)

This is the work plan for a single integration PR. Each section ends in an executable check. Work against the actual integration base and keep existing callers passing during migration. Follow [the contributor contract](../../AGENTS.md). Reopen a decision when the implementation requires an architectural departure or exposes a contradiction.

## 1. Protect scalar behavior before changing declarations

- [ ] Reproduce the [baseline](performance.md) and freeze representative candidates and their outputs. Specify scaling explicitly on both sides.
- [ ] Extend the [API usage specs](../../test/HeuristicLib.Tests.ApiUsageSpecs/MachineLearning/Supervised/Regression/SymbolicRegressionRedesignSpecs.cs), [vertical example](../../test/HeuristicLib.Tests.Scenarios/Core/Problems/MachineLearning/SymbolicRegressionVerticalSliceScenario.cs) and [documentation example](../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs) together.
- [ ] Audit current callers by meaning before changing any method whose name survives. Include parsing, formatting, serialized formulas, reflection, indirectly constructed spaces, Python integration and samples. Do not blanket-replace text.
- [ ] Run [S1](acceptance.md#s1-ordinary-regression) on the base and again after the first complete edit, compile, score, refine and predict cycle.

| At the base revision                      | Migration check                                                                                                                          |
| ----------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| `ExpressionDraft.Constant(double)`        | Preserve adjustable semantics with `Parameter`. Watch for integer literals changing coordinate type.                                     |
| `FixedConstant` and literal declarations  | Use fixed `Constant` and preserve value, dtype and any display name.                                                                     |
| `OperationSymbol` filters                 | Use `Arity` for branches and `FunctionSymbol` only for child-only calls. Include branches with structural payloads.                      |
| Operation-only constructor with variables | Recreate its terminal choices. Preserve an explicitly empty constant list. Do not pass an operations-only list as a complete vocabulary. |
| Omitted scaling or raw `ToRegressor`      | Pin existing raw behavior where intended. Use `problem.CreateModel` when reproducing a calibrated score.                                 |
| Tree `Complexity` alias                   | Use length if the caller meant size. Choose an explicit complexity metric otherwise.                                                     |

## 2. Establish the expression core and grammar

- [ ] Update [symbols, draft authoring and editing](../../src/HeuristicLib/Encodings/SymbolicExpressions). Preserve specialized nodes. Test shared bindings, typed payloads, deterministic extraction and immutable replacement.
- [ ] Exercise one scalar, categorical, vector reduction and batch example before committing to storage layout. Coordinate data and predictor changes with [#14](https://github.com/heal-research/HeuristicLib/issues/14).
- [ ] Implement the first restricted case from [#24](https://github.com/heal-research/HeuristicLib/issues/24). Bind grammar, signatures, hard rules and budgets through the same placement and builder. Check creation, crossover, mutation, insertion and bounded repair.
- [ ] Compare unrestricted and grammar workloads separately. Preserve the existing fast path. Demonstrate the log restriction in [S2](acceptance.md#s2-constrained-composition).

## 3. Compose and fit

- [ ] Complete shape-aware execution and user-defined symbols. Test temporary buffer ownership, branch execution, numerical validity and scalar performance.
- [ ] Bind templates, warm starts, scopes and named outputs. Preserve identity across search-setting changes. Run [S3](acceptance.md#s3-shared-parameters) against both explicit and generated candidates.
- [ ] Implement selection, bounds, derivative rules, refinement, calibration and frozen prediction. Confirm joint gradients against numerical references.
- [ ] Verify category mappings, grouped coefficients and multi-target prediction in [S4](acceptance.md#s4-categories-and-outputs).

## 4. Integrate and verify

- [ ] Complete the combined template, grammar, physical dimension and shape checks in S2. Retain the distinction between sample evidence and proof.
- [ ] Exercise structural matching, point selection, library injection and simplification in [S5](acceptance.md#s5-transfer-and-custom-operations). Verify [S6](acceptance.md#s6-simulation-loss) with a host-owned numerical integrator.
- [ ] Integrate the domain-only estimator. Keep settings independent of the optimizer. Test changing input schemas, per-body restrictions, feature selection, explicit catalogues and adding a symbol to inferred defaults.
- [ ] Coordinate portable identities, coordinates and prediction transforms with [#9](https://github.com/heal-research/HeuristicLib/issues/9). Keep experiment axes and general configuration conventions in [#165](https://github.com/heal-research/HeuristicLib/issues/165) and [#164](https://github.com/heal-research/HeuristicLib/issues/164).

## 5. Finish the PR

- [ ] Migrate every affected caller and update executable user examples. Retain useful placement, propagation and template diagrams in maintained documentation. Run the [relevant suites](../../test/README.md), formatting, API, scenario, documentation and affected Python checks.
- [ ] Publish the comparison methodology, integrated results and any regressions for review. Keep an inventory of remaining legacy consumers. Removal from the legacy folders needs explicit approval after the grammar comparison.
- [ ] Keep namespace reorganization separate. Check the final public API against the six scenarios. Explain deviations on the owning issues before changing accepted architecture.
- [ ] Preserve the investigation archive independently. Transfer the needed rationale to the issues, the contracts to the code and the examples to the guide. Remove this temporary directory before the final squash and verify the PR diff excludes it.
