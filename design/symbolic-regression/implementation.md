# Implementation plan

[Overview](README.md) · [Acceptance scenarios](acceptance.md) · [Performance reference](performance.md)

Use one integration branch and one PR. Each milestone ends with a working build, focused tests and evidence for the behavior it introduces. Check off work only when its exit check passes. The milestones are internal review points.

| Milestone                                                  | Demonstration                                            | Scenarios    |
| ---------------------------------------------------------- | -------------------------------------------------------- | ------------ |
| [1. Baseline](#m1-freeze-the-scalar-reference)             | Replay scalar behavior and measure costs                 | S1 reference |
| [2. Expressions](#m2-establish-the-expression-core)        | Edit and share parameters without changing a parent      | S1, S3       |
| [3. Execution](#m3-bind-arrays-and-execute-batches)        | Compute the same result in one batch or row by row       | S2, S5, S6   |
| [4. Search](#m4-constrain-creation-and-variation)          | Create and edit grammar-valid trees                      | S2, S5       |
| [5. Templates](#m5-bind-templates-and-outputs)             | Search two bodies, reuse one and evaluate named outputs  | S2–S4        |
| [6. Regression](#m6-fit-parameters-and-freeze-predictions) | Fit once and predict on held-out data                    | S1, S3, S4   |
| [7. Constraints](#m7-check-dimensions-and-behavior)        | Explain a behavioral failure despite zero training error | S2, S4       |
| [8. Integration](#m8-integrate-the-public-workflows)       | Run both caller paths and the six complete examples      | S1–S6        |

Start in order. Preserve the existing scalar workflow throughout. When a public contract changes, migrate its callers, examples and tests together. Follow the [contributor contract](../../AGENTS.md). Reopen a decision only for a concrete architectural conflict or new evidence.

## M1 Freeze the scalar reference

The fixtures, measurements and bound migration sites are recorded in the [scalar baseline](baseline.md).

- [x] Record the integration base, SDK, runtime and hardware. [Replay the workload](performance.md#replay-the-baseline) before changing any declaration. Capture timings, allocations, pool size and validity. Keep a fixed set of trees, bindings, inputs and raw and calibrated predictions for later comparisons.
- [x] Pin scaling explicitly. Exercise the existing [API usage specifications](../../test/HeuristicLib.Tests.ApiUsageSpecs/Problems/SymbolicRegression/SymbolicRegressionRedesignSpecs.cs), [vertical scenario](../../test/HeuristicLib.Tests.Scenarios/Problems/SymbolicRegression/SymbolicRegressionVerticalSliceScenario.cs) and [documentation example](../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs). Reproduce the arithmetic in [S1](acceptance.md#s1-ordinary-regression) with existing APIs.
- [x] Confirm the [migration inventory](performance.md#migration-scope) against bound symbols. Include saved text, parsing, formatting, reflection, indirectly constructed spaces, Python integration and samples.

**Exit check.** Another checkout of the same revision can replay the fixtures, compute the expected values and run all seven workloads. Keep the fixtures independent of the random sequence of future creators.

| At the base revision                      | Migration check                                                                                                                          |
| ----------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| `ExpressionDraft.Constant(double)`        | Preserve adjustable semantics with `Parameter`. Watch for integer literals changing coordinate type.                                     |
| `FixedConstant` and literal declarations  | Use fixed `Constant` and preserve value, dtype and any display name.                                                                     |
| `OperationSymbol` filters                 | Use `Arity` for branches and `FunctionSymbol` only for child-only calls. Include branches with structural payloads.                      |
| Operation-only constructor with variables | Recreate its terminal choices. Preserve an explicitly empty constant list. Do not pass an operations-only list as a complete vocabulary. |
| Omitted scaling or raw `ToRegressor`      | Pin existing raw behavior where intended. Use `problem.CreateModel` when reproducing a calibrated score.                                 |
| Tree `Complexity` alias                   | Use length if the caller meant size. Choose an explicit complexity metric otherwise.                                                     |
| Variable sampling weights                 | Change sampling frequencies without rejecting trees already admitted by the same vocabulary.                                             |

## M2 Establish the expression core

The results and their limits are recorded in [Expression core](expression-core.md).

- [x] Update [symbols, draft authoring and editing](../../src/HeuristicLib/Problems/SymbolicRegression). Separate payload from arity. Migrate fixed and adjustable literals, including integer overloads. Preserve specialized storage.
- [x] Implement scoped parameter identity, immutable edits, point-based extraction and ordered inspection. Test independent occurrences, shared names, conflicting declarations and retained recipient bindings.

**Exit check.** The [three-coordinate example](expressions.md#fixed-and-adjustable-quantities) round-trips with sharing intact. Editing one occurrence preserves the parent. Rerun scalar compilation, mutation and crossover. Measure ordinary node size.

## M3 Bind arrays and execute batches

M3 has two parts. Each part is reviewed, inspected and committed on its own.

**Part a, data**

- [x] Implement [arrays, columns and schemas](execution.md) with scalar, vector and zero-column examples. One schema type serves tables, formulas and fitted models. Coordinate with [#14](https://github.com/heal-research/HeuristicLib/issues/14). Category columns are not part of M3.

**Exit check of part a.** Existing scalar columns keep their results and their speed. A schema read from a table equals the same schema written by hand. A mismatch names every missing or unsuitable column.

**Part b, computation**

- [x] Bind types, promotions and broadcasting, with `Sum` and `Mean` as the first reductions. Evaluate tables and plain numbers in one way. Reuse buffers within a call. Exercise concurrent execution and numerical failures.
- [x] Add the remaining functions, comparisons, logical operations and reductions, with derivatives where they exist.
- [x] Add external functions with their own derivatives, and conditional branches.
- [x] Let a function written outside the library emit its own instructions, as `Symbols.Sigmoid` does, by deriving from `FunctionSymbol`. It can override its complexity score, but does not have to. The built-in functions use the same members.
- [x] Calculate exponentials, logarithms, powers, trigonometric and hyperbolic functions in [one way for every row](execution.md#operation-contracts), so that the same seed gives the same result on the same computer. The [fixed pool](baseline.md#fixed-pool) changed in two scores.

**Exit check of part b.** The spectrum in [S2](acceptance.md#s2-constrained-composition) reduces per row. After restoring the order, shuffled or split rows give the same predictions. Run the custom operation in S5 and a single integration step in S6. A copy of `Symbols.Sigmoid` written in a test project gives the same results, derivatives and complexity score. Compare compile and interpret costs with `main`, because [M2 used up the budget for compile](expression-core.md#starting-point-for-milestone-3). Bound the [expanded size of nested definitions](expression-core.md#limits).

## M4 Constrain creation and variation

M4 has two parts. Each part is reviewed, inspected and committed on its own.

**Part a, types**

- [x] Implement the [space, placement and builder](search.md) for result types, lengths and depths. Add the selection of one element or a segment of an array, and default symbols from the data. Preserve the unrestricted path. Test rejection, undo and bounded failure.
- [x] Let Grow, Full, population scheduling, crossover, substitution and shrink use the placement. Compare complete membership with every successful edit.

**Exit check of part a.** In small spaces, the builder reaches exactly the formulas of a complete enumeration. Long random runs of all operators only return formulas that the space contains and that compile. The fixed pool keeps its trees and scores. Compare ordinary creation, mutation and crossover with `main`, because [M2 slightly exceeded the budget for creation](expression-core.md#starting-point-for-milestone-3).

**Result of part a.** A whole search takes as long as on `main` (−1 %). Creation takes 3 to 8 % longer, node replacement 21 %, local perturbation 30 % and compile 13 %, at most 0.22 µs per call. Most of this is older than M4. Shrink, crossover and evaluation are 17 to 21 % faster. Building a space takes 8 instead of 2.5 µs, once per space.

**Part b, structure**

- [x] Add grammar membership and structural rules to the space, placement and builder. Test correlated alternatives.
- [x] Add insertion, child promotion, repair and stacked point preferences.

**Exit check of part b.** The log grammar in S2 accepts only variable arguments. No illegal point re-enters selection in S5. Compare ordinary creation, mutation and crossover with `main` once more. Run the separate legacy grammar comparison for [#24](https://github.com/heal-research/HeuristicLib/issues/24) without editing legacy code.

**Result of part b.** A whole search takes as long as on `main` (−1 %). Against the end of part a, it takes 0.3 % longer, single operations take at most 3 % longer, and `Contains` and shrink are 46 and 30 % faster. The ten-round comparison of the repository's benchmarks with `main` shows creation +10 %, compile +11 %, evaluation of a single formula +8 %, fitting +7 % and crossover −9 %. In 1.9 million formulas from 800 small random spaces, `Contains` agrees with a separate checker that reads the grammar and the rules as written. Creators and the builder reach every formula of the complete lists and no other. All operators only return formulas of the space.

The comparison for #24 uses the log grammar from S2 as a grammar of the space and as a list of allowed children in the old code, with 1,000 parents of 25 nodes on average. Times in microseconds per call:

| Operation        | No grammar | Grammar | Old grammar |
| ---------------- | ---------: | ------: | ----------: |
| Creation         |       1.00 |    14.0 |        30.7 |
| Subtree mutation |       0.44 |     6.1 |        13.7 |
| Node replacement |       0.16 |     4.4 |         4.0 |
| Crossover        |       0.39 |     4.3 |         6.6 |
| `Contains`       |       0.27 |     1.2 |         1.0 |

Creation is the probabilistic creator. Its new formulas have 15 nodes with the grammar and 25 in the old code. A grammar or rule makes the operators the larger part of a cheap search. At 500 rows without fitting, they take 63 % of the time with the grammar and 57 % with one rule, against 21 % in an ordinary search. With ten fitting iterations it is at most 12 %.

## M5 Bind templates and outputs

The milestone has three parts. Each ends with an inspection.

**Part a, categories**

- [x] Decide how a table stores categories, for [#14](https://github.com/heal-research/HeuristicLib/issues/14): as a [column kind of its own](execution.md#category-columns).
- [x] Add parameters and constants by category and `Switch` to formulas, fitting, search, text and exports.
- [x] Let a function share its numbers between all its places in a formula.
- [x] Read files with given columns or a schema.

**Exit check of part a.** A formula by category gives the same values, derivatives and fitted numbers as the same formula with one 0/1 column for each category. Other numbering, fewer categories and an unknown one behave as described. Searches without categories keep their trees and their speed.

**Result of part a.** A parameter by category is a function with a `Switch`, and a category is a type of value. The first version had symbols, operations and a solver of its own for categories. 52 files of the library knew categories, now 27 do. Searches without categories give identical results and take at most 1 % longer. The code is made for fewer than 10 categories: a fit with 3 categories and 1,000 rows takes 0.05 ms, and with 100 categories 15 ms. With three columns of 8 categories, a fit takes 0.2 ms.

**Part b, templates**

- [ ] Implement [formal arguments, repeated calls and local spaces](templates.md). Check warm starts, joint limits, contextual targeting, crossover and extraction. Keep the fixed root out of eligible body edits.

**Part c, several outputs**

- [ ] Compile named outputs with one parameter order. Verify explicit sharing, output selection and a categorical binding across outputs.

**Exit check.** S3 admits lengths (7, 1) and rejects (1, 7) under local caps (7, 5). Repeated calls use one body. A change to a shared binding reaches both outputs in S4. Increasing a budget preserves lookup.

## M6 Fit parameters and freeze predictions

- [ ] Implement [metrics, scaling and model creation](regression.md). Keep calibration consistent across scoring, fitting and export. Exercise raw and scaled prediction, negative slopes, constant predictions and subset fitting.
- [ ] Evaluate a compiled formula with other parameter values, in the same parameter order as fitting.
- [ ] Add selected joint differentiation, bounded Levenberg–Marquardt and derivative-free coordinate search. Compare gradients with numerical references. Run an existing real-vector optimizer on the same selected residual problem through `ParameterFittingProblem`.
- [ ] Verify categories in fitted models, joint losses, constant-target policy and per-target prediction. Coordinate portable model identity and transforms with [#9](https://github.com/heal-research/HeuristicLib/issues/9).

**Exit check.** The explicit route predicts −17 in S1. S3 fits one shared coordinate across calls. S4 reproduces all predictions without access to training rows. Compare evaluation and the complete GA run with `main`.

## M7 Check dimensions and behavior

- [ ] Add [physical dimension propagation](constraints.md), hard admission and optional violation scores. Cover inferred, ambiguous and inconsistent units. Check both template bodies and final outputs.
- [ ] Bind local and final shape checks, sampled scores, explicit constrained calibration and interval verification. Cover missing evidence, disconnected domains, counterexamples and budget exhaustion.

**Exit check.** Reproduce the complete S2 table and show which rule fails. Check it again after export. Verify that incompatible physical dimensions can independently fail admission. Partial category coverage in S4 cannot establish proof.

## M8 Integrate the public workflows

- [ ] Complete [transfer, recognition and simplification](applications.md). Demonstrate S5 and the host-owned trajectory loss in S6. Verify that structural edits and rewrites preserve required bindings.
- [ ] Implement the domain-only estimator using the shared problem binding path. Resolve the [two caller tests](regression.md#estimator-integration) against the working space and template APIs. Record the default run settings in a replay test. Match both routes on fixed candidates before comparing seeded runs.
- [ ] Publish executable examples for S1–S6 in their appropriate suites. Retain the useful placement, propagation and template diagrams in the guide. Check all migrated callers, including the inventory of legacy consumers.

**Exit check.** All six [acceptance scenarios](acceptance.md) pass together. Report matched scalar measurements, grammar comparisons and any regressions. Verify that unused optional features add no storage to ordinary nodes.

## Validation and handoff

At each milestone use the [validation order](../../test/README.md#validation-order). Run a Release build and the affected suites. Include API usage checks for public changes. Run builds sequentially per checkout. Record the revision, commands and results with each checkpoint. Investigate breaches of the [scalar budget](performance.md#measurement-protocol) at the first affected milestone.

- [ ] Run the full solution tests, formatting and analyzer checks, documentation build and affected Python tests. Check the final API against all six examples.
- [ ] Keep namespace work, experiment axes [#165](https://github.com/heal-research/HeuristicLib/issues/165) and general configuration conventions [#164](https://github.com/heal-research/HeuristicLib/issues/164) separate. Legacy removal needs explicit approval.
- [ ] Preserve the investigation archive. Transfer lasting rationale, test fixtures and examples to maintained locations. Follow the approval rules for issue updates and pushes. Remove this temporary directory before the final squash and verify the PR diff excludes it.
