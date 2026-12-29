# Scalar baseline

[Overview](README.md) · [Implementation plan](implementation.md#m1-freeze-the-scalar-reference) · [Performance reference](performance.md)

Evidence for milestone 1, recorded on 29 December 2026. The library is unchanged from the integration base `0b1d564ee`, whose code outside `design` equals `ebf194b01`. Later milestones compare against these fixtures, measurements and migration sites.

| Environment | Value                                                                                         |
| ----------- | --------------------------------------------------------------------------------------------- |
| SDK         | 10.0.405, selected by `global.json`                                                           |
| Runtime     | .NET 10.0.16, x64, vector width of four doubles                                               |
| Processor   | Intel Core Ultra 7 265, 8 performance and 12 efficiency cores, no simultaneous multithreading |
| System      | 128 GB memory, Windows 11 build 26300, high performance power plan                            |

## Fixed expressions

[SymbolicRegressionReferenceTests](../../test/HeuristicLib.Tests/Problems/MachineLearning/Supervised/Regression/SymbolicRegressionReferenceTests.cs) keeps eight expressions with four training and two held-out rows. No case draws a random number. Each case pins:

- its text with marked constants
- the symbol of every node, which must be the instance from the search space in the built, the parsed and the edited tree
- its parameter values in binding order, and the predictions after installing other values, with the parent unchanged
- raw predictions and MSE with `useLinearScaling: false`
- slope, intercept, calibrated predictions and MSE with `useLinearScaling: true`

Every new test sets `useLinearScaling` and the constants of its space explicitly, so later changes of those defaults do not alter the reference. Existing callers are unchanged.

The cases include fixed values without a parameter, equal fixed and adjustable values, one draft used twice, an adjustable constant, and an expression that is constant on the training rows only. A separate test covers [S1](acceptance.md#s1-ordinary-regression). Raw `2x` gives 6 at `x = 3` with an MSE of 275/3. Calibration gives slope −3, intercept 1, prediction −17 and an MSE of zero within 1e-12.

[expected_values.py](baseline/expected_values.py) derives the literals with exact fractions and 50-digit decimals. It does not use HeuristicLib.

The tests fail for each of seven faults injected into separate clones:

| Fault                                                       | Failed of 33 |
| ----------------------------------------------------------- | -----------: |
| Calibration slope without its sign                          |            1 |
| Constant prediction mapped to the wrong mean                |            2 |
| Inverted scaling flag                                       |           17 |
| Parameters installed in reverse order                       |            3 |
| Adjustable draft constant built as a fixed one              |           14 |
| Built node keeps the symbol of its draft                    |           16 |
| Edited constant gets an equal symbol from outside the space |            7 |

The current API has no `CreateModel` and no shared parameters. The calibrated predictor is `expression.ToRegressor().FitLinearScaling(trainingData)`, and reusing a draft creates independent parameters. Shared names belong to milestone 2.

## Validation

| Check                                           | Base `0b1d564ee`         | With the M1 files        |
| ----------------------------------------------- | ------------------------ | ------------------------ |
| Release build of the solution                   | 0 errors, 156 warnings   | 0 errors, 156 warnings   |
| `SymbolicRegressionRedesignSpecs`               | 11 passed                | 11 passed                |
| `SymbolicRegressionVerticalSliceScenario`       | 1 passed                 | 1 passed                 |
| `SymbolicRegressionExampleDocumentationSpecs`   | 1 passed                 | 1 passed                 |
| `SymbolicRegressionReferenceTests`              | –                        | 33 passed                |
| `HeuristicLib.Tests`, whole suite               | 5,145 passed, 37 skipped | 5,178 passed, 37 skipped |
| `HeuristicLib.Tests.ApiUsageSpecs`, whole suite | 283 passed               | 283 passed               |
| `HeuristicLib.Tests.Docs`, whole suite          | 259 passed               | 259 passed               |
| `HeuristicLib.Tests.Experimental`, whole suite  | 594 passed, 5 skipped    | 594 passed, 5 skipped    |
| `HeuristicLib.Tests.Scenarios`, whole suite     | 64 passed, 1 skipped     | 64 passed, 1 skipped     |

No test failed, and the three named classes and the new class skipped none. The base column comes from a separate clone without the M1 files.

```console
dotnet restore
dotnet build --configuration Release --no-restore --no-incremental
dotnet test --project test/HeuristicLib.Tests.ApiUsageSpecs/HeuristicLib.Tests.ApiUsageSpecs.csproj --configuration Release --no-build --filter-class '*SymbolicRegressionRedesignSpecs'
dotnet test --project test/HeuristicLib.Tests.Scenarios/HeuristicLib.Tests.Scenarios.csproj --configuration Release --no-build --filter-class '*SymbolicRegressionVerticalSliceScenario'
dotnet test --project test/HeuristicLib.Tests.Docs/HeuristicLib.Tests.Docs.csproj --configuration Release --no-build --filter-class '*SymbolicRegressionExampleDocumentationSpecs'
dotnet test --project test/HeuristicLib.Tests/HeuristicLib.Tests.csproj --configuration Release --no-build --filter-class '*SymbolicRegressionReferenceTests'
python design/symbolic-regression/baseline/expected_values.py
```

The whole suites use the same commands without `--filter-class`.

## Measurements

The workload ran ten times on 29 December 2026, pinned to the eight performance cores with nothing else started. Seeded runs, which draw the pool, alternated with runs that read the [fixed pool](#fixed-pool). The table gives the median and range of five per-run medians in µs. The last column gives the allocated bytes per unit in the final batch of the seeded runs.

| Workload              | Seeded median |     Seeded range | Fixed pool median | Fixed pool range | Allocated bytes |
| --------------------- | ------------: | ---------------: | ----------------: | ---------------: | --------------: |
| Compile               |        0.6746 |    0.6488–0.7106 |            0.6663 |    0.6634–0.7322 |         2168.86 |
| Interpret             |        1.8653 |    1.7980–1.8798 |            1.8287 |    1.8191–1.8921 |           51.25 |
| Evaluate with scaling |        3.3010 |    3.2193–3.3751 |            3.2360 |    3.1942–3.3931 |         2356.13 |
| Cross                 |        0.3798 |    0.3639–0.3922 |            0.3787 |    0.3624–0.4137 |          379.80 |
| Mutate                |        0.3527 |    0.3440–0.3756 |            0.3540 |    0.3458–0.3812 |          783.04 |
| Create                |        0.9635 |    0.9095–1.0042 |            0.9458 |    0.9084–0.9784 |         3204.04 |
| GA with refinement    |       51242.3 | 42178.8–127490.3 |           45541.6 |  44309.1–60392.3 |    about 189 MB |

**Create and the GA do not use the fixed pool, and mutate uses it only for the parents.** Create and the GA draw their own trees. Mutate grows each replacement subtree with the code of `GrowTreeCreator`. A changed creator can therefore change the work of all three. Every batch starts from the same job seed in both modes, so on the base revision both columns do the same work.

The five seeded runs allocated the same bytes for every workload except cross (379.80 to 379.82) and the GA (188.9 to 189.1 MB). The fixed pool runs matched the column except for create, which allocated 3204.10 to 3223.97 bytes, and small differences in the GA. Create draws the same trees in both modes, and the cause of its difference is unknown. The [earlier run](performance.md#reference-for-the-ordinary-path) had already recorded 3223.90 bytes. The same code and seed produced both values, so a difference of about 20 bytes per tree is no evidence of a change. The counter is process-wide. That is a property of the measurement, not a finding about the cause.

Every run printed `logicalCpus=8`, `affinity=0xC03C3` and `pool=1000 totalNodes=13498 rows=500`. The workload stops if a tree is outside the space.

To repeat this, run the [replay](performance.md#replay-the-baseline) on an idle machine and continue in the same PowerShell session. The mask selects the performance cores of this processor. Another processor needs its own mask.

```powershell
[Diagnostics.Process]::GetCurrentProcess().ProcessorAffinity = 0xC03C3
$sha = git rev-parse --short HEAD
1..5 | ForEach-Object {
    dotnet run --no-build --file $probe -c Release -- $sha
    dotnet run --no-build --file $probe -c Release -- $sha design/symbolic-regression/baseline/fixed-pool.tsv
}
```

### Limits of these numbers

- The seeded and fixed ranges overlap for every workload. These runs show no difference between the two modes, and they do not show what causes the variation.
- The per-run medians of one workload vary by 4 to 14 percent, and those of the GA by up to a factor of three. A single run cannot decide the 5 percent budget. Alternate both revisions and compare several runs.
- Sessions differ as well. Five pinned seeded runs earlier that day had medians of 0.6264, 1.7013, 3.1689, 0.3575, 0.3310, 0.8639 and 40864.6 µs in the order of the table. Without the GA, the medians of the later session were 4 to 12 percent higher. The library was the same, and the workload differed only in reading its arguments, checking the pool size and printing its settings. The cause is unknown. Compare revisions only within one session.
- The fastest GA iteration of each run took 39.3 to 43.1 ms, a narrower range than its medians. Report it as well.
- These are results from one machine. Retained node size and aged populations were not measured.
- The [earlier numbers](performance.md#reference-for-the-ordinary-path) come from the same library code, compiled in another project. A difference from this table is no change in the library, and its cause was not examined.

### Fixed pool

[fixed-pool.tsv](baseline/fixed-pool.tsv) holds the 1,000 trees of the workload as text, each with its calibrated MSE. [fixed-pool.cs](baseline/fixed-pool.cs) checks them:

```console
dotnet run --file design/symbolic-regression/baseline/fixed-pool.cs -c Release -- seeded design/symbolic-regression/baseline/fixed-pool.tsv
```

On the base revision `seeded` confirms that text, scores and trees equal the seeded pool. Once a creator draws differently, use `check`, which leaves out the comparison with the creator.

All 1,000 trees are valid, but only 531 have a finite score. The other 469 score `NaN`. The file therefore shows which trees fail, but not why or on which rows.

The tool exits with 1 if a tree or score differs, and with 2 for a wrong mode or argument count, a missing or malformed file, or a file without exactly 1,000 trees and 13,498 nodes. It also reports a score replaced by an infinity, by `NaN` or by a value with a relative difference of 1e-6.

The workload reads only the expressions. It stops on an unparsable tree, a tree outside the space or a wrong pool size, but does not notice a missing or malformed score. Only the tool validates scores.

Both were run with a missing, an empty, a truncated and an extended file, with 1,000 trees of the wrong total size, and with an unparsable tree. All were rejected. A line without a score and the replaced scores were run with the tool only.

## Migration sites

[migration-scan.cs](baseline/migration-scan.cs) binds the C# code of all 11 projects in the solution through the compiler. It read all 1,287 C# files of the base revision without load failures, compilation errors or unresolved names, and any of these fails the command. Loading reports one warning, that the reference to the `HeuristicLib.Analyzers` project has no matching metadata reference. With an output path it also writes every site with file and line.

```console
dotnet run --file design/symbolic-regression/baseline/migration-scan.cs -c Release -- HEAL.HeuristicLib.slnx sites.tsv
```

The base revision has 1,030 sites in 70 files. They cover more categories than the [536 syntax matches](performance.md#migration-scope). The scan on this branch reports 1,072 sites in 71 files and 564 syntax matches, because it includes the new test class.

Of the 536 matches, 524 bind to the types this work changes. The other 12 need no migration: five legacy problems behind a `using` alias, four calls of a test helper named `GetConstants`, two calls on the automatic differentiation builder and one on `Instruction`.

The table counts sites of the base revision. A creation is a constructor call, including `new(...)`. Parameters, fields and other references to a type are counted only for `OperationSymbol`.

| Migration check                            | `src` | `test` | Where to look                                                                                  |
| ------------------------------------------ | ----: | -----: | ---------------------------------------------------------------------------------------------- |
| Adjustable `ExpressionDraft.Constant`      |     2 |     89 | Two calls pass an integer: `InfixExpressionParserTests` and `ExpressionFormatterTests`         |
| `ExpressionDraft.FixedConstant`            |     3 |    138 | Five calls pass an integer, also in `SymbolicRegressionRedesignSpecs`                          |
| `EvolvableConstantSymbol` created          |     7 |     40 | Four in the Python interop                                                                     |
| `FixedConstantSymbol` created              |     2 |     36 | Includes one call of `Symbols.FixedConstant`                                                   |
| `OperationSymbol` references               |    43 |     17 | Patterns in `ExpressionTreeSearchSpace` and `NodeReplacementMutator`, all formatters, interop  |
| Space without a constants argument         |     0 |     13 | These rely on the implicit adjustable constant                                                 |
| Space with an explicitly empty list        |     0 |     49 | Creator, crossover and mutator tests. Keep them empty                                          |
| Space with constants given                 |     4 |     15 | All four in `src` are Python interop                                                           |
| Space from a symbol list                   |     1 |     33 | `ExpressionDraft.Build(symbols)` creates one internally. No caller outside the draft uses it   |
| Space created with weights                 |     0 |      8 | `SymbolicExpressionSearchSpaceTests`. Six pass a weight list and two pass pairs                |
| Problem with scaling omitted               |     0 |     24 | See [omitted scaling](#omitted-scaling)                                                        |
| Problem with explicit scaling              |     5 |      4 | Four in the Python interop. The sliding window problem copies the setting of its inner problem |
| Raw predictor (`ToRegressor`, constructor) |     1 |     14 | Three further tests fit scaling explicitly                                                     |
| Raw `Evaluate` extension                   |     9 |     83 | `InteractiveSymbolicRegression.PredictValues` is the only one in `src` outside the core        |
| Tree `Complexity` alias                    |     0 |      1 | `SymbolicExpressionTests`. The separate metric has three test references                       |
| `VariableSymbol` created with weights      |     0 |      7 | `Contains` compares variable names, so changed weights keep membership today                   |
| `VariableSymbol` created without weights   |     2 |     69 | The factory `Symbols.Variable` creates one more and forwards its optional weights              |
| `Symbols.Variable` calls                   |     0 |      3 | All omit weights. Two in `ExpressionTreeBuilderTests`, one in `SymbolicExpressionTests`        |
| Copy through `with`                        |     0 |     13 | Nine spaces and four variable symbols. Seven of them set weights                               |
| Parser calls                               |     – |     64 | 57 use the default, which reads a bare number as fixed                                         |

No caller passes explicit `null` weights to a space or a variable symbol. The scan lists omitted, `null`, forwarded and given weights separately.

### Omitted scaling

Twenty-four problems omit `useLinearScaling` and therefore score raw predictions today. This milestone leaves them unchanged. Milestone 6 changes the default and must decide each of them first. With the default switched to `true` in a separate clone, seven tests failed:

- `SymbolicRegressionProblemTests.Evaluate_OptionallyFitsLinearScalingWithoutChangingExpression` reads the default itself.
- Four of the five `SlidingWindowRegressionTests` that build such a problem compare raw predictions.
- `NumericParameterFittingSpecs.FittingNumericParametersDuringASymbolicRegressionRun` requires a run with fitting to reach a lower error than the same run without it.
- `SymbolicRegressionExampleDocumentationSpecs` checks the training error, the raw predictions and the printed output of the example.

The tests of the other sites passed. This does not show that they are independent of the default. `SymbolicRegressionVerticalSliceScenario` compares the raw error of the best expression with its score and passed nevertheless. The reason was not examined. `SymbolicRegressionDocumentationSpecs` writes the raw predictions and the score of its best expression into a figure of the guide. Decide both in milestone 6 as well.

### Consumers the compiler does not see

- **Text.** Nothing in `src` stores or serializes an expression. The markers `param(...)` and `fixed(...)` appear in 16 strings of four test files, plus the new fixtures and the fixed pool.
- **Uncompiled guide code.** `docs/guide/domains/symbolic-regression.md` has ten C# blocks that no test compiles:

  | Line     | Content                                                           |
  | -------- | ----------------------------------------------------------------- |
  | 20       | Space with omitted constants                                      |
  | 98       | Weighted mutator choice                                           |
  | 111, 119 | Problems with omitted scaling, the second with a length objective |
  | 158      | Genetic algorithm                                                 |
  | 196, 209 | Refiner and its application rate                                  |
  | 235, 242 | Raw `Evaluate` on the expression and on the compiled expression   |
  | 275      | `ToRegressor` and its raw predictions                             |

- **Guide prose.** The same page names `Symbols.FixedConstant` and `Symbols.Constant` (lines 34, 35 and 50) and explains variable weights, `Contains`, `Complexity`, scaling and `FitLinearScaling`. `data-and-machine-learning.md` explains `ToRegressor` (line 42) and scaling (from line 112, with the problem setting at line 138). `symbolic-expressions.md` explains the parser defaults and constant markers.
- **Python calls.** `fit.py`, `python_interop.py`, `app.py` and two notebooks load the interop classes by name. `fit.py` passes `treeLength`, `treeDepth` and `useLinearScaling` by keyword. `app.py` passes all arguments of `Run` by position, and both notebooks do so for `RunDefault`, so a reordered parameter can go unnoticed. Settings such as `Refiner.MaximumIterations` are paths in strings.
- **Demonstrator.** `app.js` hardcodes symbol names such as `add` and `constant`, the default selection, and the keys of settings and messages. `app.py` parses the output of `FormatTree` with SymPy. `test_demonstrator.py` pins the resulting LaTeX and the messages.
- **Interop configuration.** `SymRegExperimentParameters` holds tree limits, refinement iterations and scaling. `ProblemGeneration` builds its space and problem, and `PythonGenealogyAnalysis` adds the default creator, crossover, mutators and refiner.
- **Scaling in Python.** The interop entry points that create a problem enable scaling by default, while `PredictValues` and `FormatTree` use the raw tree. The demonstrator therefore shows raw curves beside calibrated R² values. `python-symbolic-regression.md` documents this for `Run`. Decide in milestone 6 whether these calls return the calibrated model.
- **Tests that use reflection or source text.** `LayerDependencyTests` checks source dependencies between layers. `AssemblyDependencyTests` names the problem in a string and checks the namespaces of the encoding and machine learning folders. `SymbolicExpressionTests` lists node and symbol types, `ReferenceCatalogDocumentationSpecs` requires a row for every operator, `OperatorTopologyTests` walks all operators, and `NoviceFrictionSpecs` limits the search spaces per candidate type. Two formatter tests compile and run generated C#.
- **Samples and legacy.** The C# sample has no site. Files in the legacy folders bind only to legacy types, so they need no change.

The documentation and Python entries come from reading the files. Python was not run, and no tool confirms that this list is complete.
