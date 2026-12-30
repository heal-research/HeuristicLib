# Expression core

[Overview](README.md) · [Implementation plan](implementation.md#m2-establish-the-expression-core) · [Expressions](expressions.md) · [Scalar baseline](baseline.md)

Evidence for milestone 2 and the simplification that followed its inspection, recorded on 30 December 2026. The starting version is this branch with `main` at `97947ee34` merged and milestone 1 complete, Git tree `7ec751e8e`. The machine and SDK are those of the [scalar baseline](baseline.md).

## What works

[ExpressionParameterSpecs](../../test/HeuristicLib.Tests.ApiUsageSpecs/Problems/SymbolicRegression/ExpressionParameterSpecs.cs) shows the main new calls in use.

- A draft states which numbers are fixed, adjustable or shared. The [three-coordinate example](expressions.md#fixed-and-adjustable-quantities) has three parameters. It evaluates, and it survives text, extraction, replacement and fitting. [SharedParameterTests](../../test/HeuristicLib.Tests/Problems/SymbolicRegression/Parameters/SharedParameterTests.cs) checks each step.
- A draft may repeat the name of a shared parameter. Every use must state the same type, bounds, start and declaration.
- An edit returns a new expression. The parent, its values and its hash code stay unchanged.
- `Symbols.Define` composes a function that is one node of the tree. Each occurrence has its own values for the parameters inside it. `Symbols.Gaussian` is written this way, in one line. `Symbols.Sigmoid` shows the other way: a class in its own file that emits its instructions directly. Outside the library, only a symbol that stores data at each occurrence can do this so far.
- Bounds hold for starts, edits, mutation and fitting. If the solver leaves them, the refiner returns the original candidate.
- Creators and mutators written outside the library supply and perturb parameter values through the same public methods as the built-in ones.
- Integers can be written, stored, edited and compared, and evaluate as Float64. Booleans can be written, stored and compared, but evaluation rejects them.

## Text form

`InfixConstantNotation.MarkAll` writes the kind, type, name and value of every number:

| Number                               | Text                         |
| ------------------------------------ | ---------------------------- |
| Fixed                                | `fixed(2)`                   |
| Fixed with a display name            | `fixed(half, 0.5)`           |
| Adjustable                           | `param(0.5)`                 |
| Shared                               | `param(a, 0.5)`              |
| Integer                              | `fixed(int(2))`              |
| Boolean                              | `fixed(true)`                |
| Parameters inside a defined function | `scaled(x, param(slope, 3))` |

A shared parameter repeats its value at every use, and parsing rejects uses that disagree.

The text does not hold everything:

- Bounds, start distributions and mutation rules are missing. Parsing with the search space restores them. If the space declares several unnamed parameters of the same number type, the text is rejected as ambiguous. Without the space, the parameters have no bounds and the default mutation.
- A defined function appears by its name only. Parsing it needs a search space that contains the function.
- A custom symbol can be written, but not parsed.

A call in backticks always means a defined function. The formatter therefore writes a defined function called `sin` as `` `sin`(x) ``, and `sin(x)` is always the built-in one.

## Validation

| Check                                           | Starting version         | With milestone 2         |
| ----------------------------------------------- | ------------------------ | ------------------------ |
| Release build of the solution                   | 0 errors, 3 warnings     | 0 errors, 3 warnings     |
| `SymbolicRegressionReferenceTests`              | 33 passed                | 33 passed                |
| `HeuristicLib.Tests`, whole suite               | 7,053 passed, 38 skipped | 7,251 passed, 38 skipped |
| `HeuristicLib.Tests.ApiUsageSpecs`, whole suite | 321 passed               | 331 passed               |
| `HeuristicLib.Tests.Docs`, whole suite          | 355 passed               | 359 passed               |
| `HeuristicLib.Tests.Experimental`, whole suite  | 575 passed, 5 skipped    | 575 passed, 5 skipped    |
| `HeuristicLib.Tests.Scenarios`, whole suite     | 68 passed, 1 skipped     | 68 passed, 1 skipped     |
| Python sample tests                             | not run                  | 24 passed                |

No test failed. The reference tests changed only in the spelling of drafts and declarations and in one comment. Their expected numbers are the same. The packaging suite was not run.

The [fixed pool](baseline.md#fixed-pool) passes in both modes, with no invalid tree, changed text, different score or different tree:

```console
dotnet run --file design/symbolic-regression/baseline/fixed-pool.cs -c Release -- check design/symbolic-regression/baseline/fixed-pool.tsv
dotnet run --file design/symbolic-regression/baseline/fixed-pool.cs -c Release -- seeded design/symbolic-regression/baseline/fixed-pool.tsv
```

A second comparison ran the same seeds through both versions. It covers all creators, the default mutators, crossover with two settings, fitting and a short genetic algorithm, each with the minimal, default and extended operations. It wrote text, complexity and score of 21,405 trees. In two runs of each version, at least 21,400 lines are byte-identical. The others differ by less than 1e-9 relative, and each version differs from itself in the same way between runs. Text and complexity of every tree outside fitting and the genetic algorithm are identical.

## Speed

The versions alternated in one session on .NET 10.0.16, pinned to the eight performance cores with nothing else started. The workloads are those of the [baseline](baseline.md#measurements). The table gives the median and range of six runs in µs.

| Workload              | Starting version       | With milestone 2       | Change |
| --------------------- | ---------------------- | ---------------------- | -----: |
| Compile               | 0.6153 (0.6037–0.6271) | 0.6385 (0.6315–0.6507) |  +3.8% |
| Interpret             | 1.7292 (1.7130–1.9479) | 1.7123 (1.7097–1.7254) |  −1.0% |
| Evaluate with scaling | 3.0707 (3.0527–3.1202) | 3.1189 (3.0831–3.2761) |  +1.6% |
| Create                | 0.8557 (0.8469–0.8597) | 0.8382 (0.8341–0.8434) |  −2.0% |
| Cross                 | 0.3518 (0.3492–0.3567) | 0.2976 (0.2941–0.3018) | −15.4% |
| Mutate                | 0.3309 (0.3266–0.3355) | 0.3309 (0.3278–0.3490) |   0.0% |

**Compile is close to the budget of 5 percent.** Two earlier sessions, before the simplification, gave +5.9% and +2.8%. In this session the code before the simplification gave +4.2%. Every session shows a slowdown. Its cause is unknown. Cheaper type checks for variables and parameters made no measurable difference.

The genetic algorithm with refinement varies too much on eight cores to decide a budget of 5 percent. Limited to one processor with `DOTNET_PROCESSOR_COUNT=1`, six alternating runs gave a median of 227.5 ms (214.2–232.9) before and 228.5 ms (223.7–234.0) after, an increase of 0.4 percent.

## Memory

Bytes that stay allocated per object, measured over 200,000 objects of each kind:

| Object                                     | Starting version | With milestone 2 |
| ------------------------------------------ | ---------------: | ---------------: |
| Unary operation                            |               40 |               40 |
| Binary operation                           |               48 |               48 |
| Variable                                   |               40 |               40 |
| Adjustable number                          |               40 |               40 |
| Fixed number created by its symbol         |               40 |                0 |
| Fixed number built from a draft            |               40 |               32 |
| Tree object                                |               24 |               40 |
| Tree object with one shared value          |                – |               80 |
| Defined function with one parameter inside |                – |              112 |

A symbol of a fixed number creates one node and reuses it. The tree object gained 16 bytes for its shared values and its cached hash code.

Bytes allocated per operation changed from 2168.86 to 2176.86 for compile, 2356.13 to 2364.13 for evaluate, 3204.04 to 3252.04 for create, 379.80 to 395.45 for cross and 783.04 to 870.83 for mutate. Interpret stayed at 51.25.

## Limits

- Nested definitions can grow exponentially, because an argument that a formula uses several times is compiled several times. Fifteen nested calls of `double(x) = x + x` compile to 65,535 instructions. Milestone 3 should bound this. It can check the expanded size before it allocates, or calculate an argument once and reuse the result.
- A function written outside the library cannot emit its own instructions without storing data, and it cannot state a complexity score. It scores 1 plus the scores of its inputs. [Milestone 3](implementation.md#m3-bind-arrays-and-execute-batches) opens both.
- Compile is close to the budget of 5 percent and exceeded it in one of three sessions on .NET 10. Milestone 3 changes the compiler and must compare with the starting version of this milestone, not only with its own.
- A program outside the repository uses the newest installed SDK. Copy `global.json` beside it, or the measurement runs on another runtime.
- The programs that alternated both versions and measured memory are not part of the repository. The [replay](performance.md#replay-the-baseline) runs the same workloads on one version.
- These are results from one machine. Aged populations were not measured.
- [migration-scan.cs](baseline/migration-scan.cs) looks for the types that this milestone removed. It serves `main` and finds few sites here.
