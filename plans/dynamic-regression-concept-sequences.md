# Explicit concept sequences for dynamic symbolic regression

## Scope and decision status

Implemented: `ConceptDriftSymbolicRegressionProblem` derives from `DynamicRegressionProblem` and changes the
generating expression at the existing epoch boundaries. It does not advance a window through a stationary dataset.
This is a custom benchmark family with an initial AutoEC matrix subset, not a port of FriedmanDrift.

## Chosen semantics

- Supply a `DynamicRegressionInstance`: a fixed input design, target catalog, explicit sequence of target indices,
  realized noise vector, ID and generation provenance. Each epoch uses one target for all rows.
- Cycle through the sequence. Repeated entries give stationary intervals; a single entry gives a stationary control.
- Inputs and one seeded Gaussian noise realization remain fixed throughout the run. Recurrence restores the same data.
  This isolates target changes. It deliberately does not model fresh stream observations or changing input distributions.
- Coefficient, variable and structural changes are expressed by the supplied targets. Noise scale, input domain and
  sample count are independent controls. There is no automatic mutation of generating expressions in this draft.
- Use the existing epoch schedule and update policy. Iteration-based updates still require the problem's iteration
  update aspect on the algorithm run. No changes to evaluation clocks or generation boundaries are needed.
- Evaluate with a single supplied prediction metric and no linear scaling. The current target is exposed for the
  existing ground-truth relative-quality evaluator. A noisy generating target is a reference, not an empirical bound;
  a noiseless reference has zero loss, so ratio normalization requires an explicit zero-loss policy or another metric.

## Alternatives and limitations

Sliding windows remain appropriate for actual stream tasks but can confound target change, sampling and concept
mixtures. Explicit sequences make the intended changes reviewable. Fixed inputs and noise also permit fitting the
particular dataset; independent validation inputs would be needed for generalization claims.

The draft does not guarantee target representability in the candidate grammar, significant prediction changes, or
adaptation difficulty. These are distinct properties. Large affine changes can be easy to repair; small structural
changes can be difficult. Repeated targets deliberately need not change the optimization landscape.

## Remaining research decisions

Choose published reference functions and clearly distinguish preserved scenarios from custom adaptations. Define
change magnitude on a separate fixed probe input design, characterize previous-target loss after each change, and
check baseline solvability. Choose recurrence patterns, persistence and noise levels before comparing racing results.
The static `DynamicRegressionBenchmarks` factory lives in Experimental's `Problems/Dynamic/Regression/Benchmarks`
grouping folder and shares the regression namespace. It materializes stationary Friedman, a custom recurring
Friedman variable-change family, and a custom polynomial structural-change family. Drift strength interpolates
between the original and changed functions; epochs per concept controls persistence. These are starting families,
not selected paper scenarios or verified reproductions of published drift generators.

## Persistence

`DynamicRegressionInstanceJson` writes schema version 1 with column values, target syntax trees, concept indices,
realized noise and provenance (generator/version/seed/parameters/source). Files preserve generated instances rather
than live problem state. Loading requires no RNG; the seed records provenance and is not the replay mechanism.
Metrics, candidate grammar, budgets and epoch schedules belong to the experiment configuration saved with results.

Target syntax uses explicit operation IDs for the supported standard operations. Unknown operations and schema
versions are rejected. Constants preserve numeric values, and variables preserve names; genotype mutation settings
and constant display names are not part of the format. This is benchmark-function persistence, not general-purpose
serialization of arbitrary expression genotypes. Finite inputs, labels, sequence indices and dimensions are checked.
Prediction evaluation still depends on the library/runtime's numeric semantics; record the code revision with paper runs.

No benchmark matrix integration or expensive experiment reruns are part of this draft.

## Bounded difficulty probes

`DynamicRegressionDifficultyProbeTests` in the AutoEC scenario folder runs a plain GA using one problem seed, one
run seed, 128 samples, population 64, mutation rate 0.2, and 1,024 problem evaluations per epoch. Original cases use
the class-level epoch count (30); additional calibration cases use six changes. The generation guard is at least 128
and grows with the requested evaluation budget, so longer requests do not stop prematurely. These are diagnostics, not
estimates with uncertainty or evidence that a particular instance is intrinsically difficult. No optimizer-performance
threshold is asserted. The composed workflow belongs in the scenario suite; focused normalization checks belong in
Experimental's unit suite.

The GA retains LM-fitted constants using `NumericParameterFittingRefiner` with five iterations per fit. This applies
to initial candidates, offspring and survivors at epoch refresh. LM's internal model/Jacobian evaluations are not
problem evaluations and do not advance the epoch schedule. Settings record the fitting budget and this accounting
boundary. Earlier probe exports with `Refiner = none` are a different algorithm configuration, not comparable runtimes.

The probe uses existing ground-truth normalization: `(MSE - reference MSE) / abs(reference MSE)`. Zero matches the
generating target; negative values are possible on noisy finite samples. Positive-noise instances keep this ratio
defined. Unit tests cover reference refresh, better-than-reference fits, and zero-reference policies. Signed infinity
is the default for a worse noiseless fit; the difference fallback is raw loss and is not dimensionless. Noise level
therefore affects the scale and interpretation of relative excess MSE across instances.

At the end of each GA step, a test-local interceptor applies due iteration updates, then the existing reevaluation
interceptor refreshes survivors before they can become parents. Do not also attach the later iteration update aspect.
The probe checks population score freshness and keeps all batches within one epoch. Reevaluations count toward the
evaluation budget. The final observed epoch contains a refresh only; only earlier epochs are complete.

Each invocation writes `instance.json`, `settings.json`, `trace.json` and `trace.csv` under a timestamped directory in
`artifacts/autoec-regression-probes`. Traces include raw and reference MSE, relative excess MSE, best observed relative
excess MSE within the epoch, epoch/target/evaluation counts and batch phase. JSON also retains the batch-best formula.
Assertions rescore survivors for diagnostics outside the problem evaluation counter; their work is not a runtime
benchmark. Best observed values reset at each epoch, including recurring targets.

Run only this bounded probe, without selecting the full paper scenario class:

```powershell
dotnet test --project test/HeuristicLib.Tests.Scenarios/HeuristicLib.Tests.Scenarios.csproj --configuration Release --no-restore --filter-class '*DynamicRegressionDifficultyProbeTests'
```

## Regression training-data contract and persistent refinement

`IRegressionProblem<TCandidate, TSearchSpace>` belongs beside the regression problem contracts in the main library.
It exposes `TrainingData` without depending on a particular representation or the Experimental assembly.
`SymbolicRegressionProblem` implements it, and `DynamicRegressionProblem` explicitly maps it to `CurrentData`.
`NumericParameterFittingRefiner` binds to the interface for expression trees and reads the data at each invocation.
`FittingData` remains an explicit fixed dataset override; it must not be populated with the initial epoch's data when
the intended behavior is adaptation.

Persistent refinement is configured on the algorithm rather than via transient `RefinementEvaluator` scoring.
Hypermutation's factory forwards the refiner to its GA. Both random-immigrant variants resolve an optional refiner
and retain its results for initial candidates, offspring and immigrants. The epoch reevaluation interceptor can
resolve that same refiner and replace survivors with fitted expressions before rescoring them. The probe and paper
symbolic-regression algorithm configurations enable LM. No expensive paper matrix is rerun for this change.

## Additional target structures and dynamics

The nonlinear catalog contains Friedman, a custom product of oscillations, and a custom analytic-quotient interaction
with input-dependent attenuation. The polynomial family remains an easy control. The new families are custom
benchmarks, not named reproductions of literature generators; their formulas are documented in the public guide.

Each nonlinear family supports change strength, endpoint persistence, irrelevant feature count and transition epochs.
Transition targets interpolate the two endpoint functions deterministically and reverse along the same path before
recurrence. The input distribution and realized noise stay fixed. Extra columns are independent distractors that
never enter any target, and adding them preserves existing relevant inputs and noise. Noise and target variance are
not automatically equalized across families, so compare raw loss and signal-to-noise ratios as well as relative loss.

The additional six-epoch probe cases cover both new structures, abrupt Friedman as a matched control, incremental
Friedman, and Friedman with 20 distractors. All use the same candidate grammar, including analytic quotient, and LM.
Older traces without analytic quotient have a different grammar; they are not an isolated dynamics comparison.
These five cases also form the regression subset of the paper matrix; they are not a full Cartesian product. Run just the calibration probe with:

```powershell
dotnet test --project test/HeuristicLib.Tests.Scenarios/HeuristicLib.Tests.Scenarios.csproj --configuration Release --no-restore --filter-method '*AdditionalTargets_ExportBoundedDifficultyTraces'
```

## Paper matrix integration

`DynamicRacingMatrix_WritesPaperScaffoldResults` uses the five nonlinear regression cases above instead of sliding-window
regression. Abrupt cases hold each target for two epochs; incremental Friedman holds each endpoint for one epoch and
inserts one interpolated target in each direction. Thus a race boundary can occur either with or without a target change.
The old sliding-window scenario remains covered independently.

Each regression instance has 128 rows and noise standard deviation 1. All cases use the same candidate grammar
(`+`, `-`, `*`, `sin`, `aq`), maximum length 63, maximum depth 10 and persistent LM with five iterations. The raced
population size and mutation-rate ranges remain 8–20 and 0.01–0.2. Objective values are relative excess MSE against
the active generating target on the realized noisy data. Zero matches that reference; negative values are valid.
Normalization does not remove differences in signal-to-noise ratio between target families.

Before parallel execution, the writer materializes one instance per case and repetition and archives it under
`instances/<case>_seed-<seed>.json` beside the batch manifest. Each run's `InstanceFile` metadata points to that file.
Algorithms and racer counts share the same materialized instance. All regression variants share seed slot zero,
preserving the prefix of input columns and realized noise for paired comparisons; the existing MPB/QAP/TSP seed slots
remain unchanged. With all local datasets available, the matrix has 28 instances and 1,680 runs (three algorithms,
two racer counts, ten repetitions). Missing local QAP/TSP files still reduce the worklist as before.

At each race restart, a test-local algorithm wrapper refits and rescores the transferred population before the child
can select parents. This also handles target changes at race boundaries while retaining racing's generation-boundary
environment updates. Refresh evaluations count toward the problem budget; internal LM work does not. Applying an
epoch-update interceptor inside the child, as in the standalone probe, would move the environment during the ending
race and is therefore not used here.

Bounded integration checks cover all five cases with all three algorithms and both racer counts, archive round trips,
paired seeds, epoch-consistent finite scores and refresh-before-child ordering. They write separate artifacts under
`artifacts/autoec-paper-smoke`, outside the full experiment batches. Run them without launching the full matrix:

```powershell
dotnet test --project test/HeuristicLib.Tests.Scenarios/HeuristicLib.Tests.Scenarios.csproj --configuration Release --no-restore --filter-method '*RegressionMatrix_*'
```

The analysis repository's `autoec_loader.py` groups `ConceptDriftSymbolicRegression` as `SymReg` and recognizes the
exported `RelativeExcessMSE` quality scale. The 30 bounded run exports load through the existing dataframe pipeline.
The full matrix has not been executed for this integration.

## Compact output and epoch-length study

The experiment switches at the top of `AutoEcPaperExperiment.cs` select the current preset:

```csharp
private const bool MatrixLowFootprint = true;
private static readonly int[] MatrixEpochLengths = [500, 1000, 2000];
private static readonly string[] MatrixProblemFamilies = ["activated-tsp"];
```

An empty family array selects the full matrix. Other keys are `moving-peaks`, `interpolated-qap` and
`concept-drift-symreg`; unknown keys are rejected. Filtering happens after seed assignment, preserving paired seeds
between focused and full runs. `MatrixScaffoldTargetEpochChanges` stays at 500. Each epoch length writes a separate
batch whose name includes its epoch length and trace mode. The manifest records length, target epoch count, compact
mode and selected families. With all six TSP instances, the preset has 360 runs per length and 1,080 runs total.
The additional production runs have not been launched as part of this change.

Compact collection retains one best-observed quality endpoint per epoch at its last legal batch boundary, plus the
best-before-change summary and all race decisions/winning configurations. It separately preserves the evaluation
timing at which each epoch's best was first observed. It omits candidate strings and all per-batch racing history.
The input's `Trace` metadata explicitly describes these omissions. `QualityCurve` remains readable by the existing
Python loader, including recomputed legal BBCP and early/late window analyses. Within-epoch convergence plots and
contender-level diagnostics require full mode (`MatrixLowFootprint = false`).

Collection discards intermediate observations during execution rather than constructing full traces and trimming
JSON afterward. Storage grows with epochs and completed races instead of evaluated batches. The algorithm's own
performance observation and scoring remain active. The existing BBCP analyzer retains one candidate per epoch
internally; compact JSON does not format or export those candidates. The legacy TSP prototype writer remains separate
and is not controlled by these matrix switches.

Every family receives the selected epoch length and 500 target changes. Generation-boundary overshoot and problem
evaluation accounting remain unchanged. Survivor refresh evaluations count; internal LM work does not. Keeping the
number of epochs fixed also keeps the number of epoch-specific exact TSP references roughly fixed: this study adds
GA work per epoch rather than reducing Concorde calls per run.

Bounded tests compare compact/full scores, endpoint and best-occurrence timings, evaluation counts and race decisions
for maximizing MPB and minimizing regression. Short writer checks cover every family and all three TSP epoch lengths.
Use their filter without launching the production study:

```powershell
dotnet test --project test/HeuristicLib.Tests.Scenarios/HeuristicLib.Tests.Scenarios.csproj --configuration Release --no-restore --filter-method '*PaperExperimentOptions_*'
```

To explicitly launch the configured experiment preset later:

```powershell
dotnet test --project test/HeuristicLib.Tests.Scenarios/HeuristicLib.Tests.Scenarios.csproj --configuration Release --no-restore --filter-method '*DynamicRacingMatrix_WritesPaperScaffoldResults'
```

## Fixed-configuration sensitivity check

`DynamicRegressionConfigurationComparisonTests.cs` adds a bounded experiment to the difficulty-probe test class.
It compares plain GA configurations without racing: population sizes 8/20 crossed with mutation rates 0.01/0.2,
using a uniform mixture of the matrix's four mutators, plus node-only and subtree-only mutation at population 8 and
rate 0.2. Subtree crossover, tournament size 3, one elite, the matrix grammar and five-iteration persistent LM stay fixed.

The three abrupt nonlinear families each use problem seed 321 and run seeds 123, 124 and 125. A common ordered
20-candidate initialization pool is generated separately for each benchmark/run seed; smaller populations use its
prefix. Each configuration receives a fresh problem and resolution state. Run seeds are paired, but subsequent
random draws diverge as algorithms take different paths. Three run seeds on one instance per family are an
exploratory check of configuration sensitivity, not evidence of statistical significance or of racing effectiveness.

All 54 runs complete six epochs of exactly 480 problem evaluations each. This budget is divisible by both population
sizes and includes initialization and survivor refitting/rescoring; it is slightly shorter than the matrix's 500.
Internal LM work is not counted. Each target persists for two epochs, so the check includes initial adaptation,
an abrupt change and recurrence. The terminal epoch's additional refresh batch is exported but excluded from scores.

Artifacts under `artifacts/autoec-regression-comparisons/<timestamp-id>` include replayable problem instances,
initial-pool expressions, `comparison.json`, `trace.csv` and `summary.csv`. JSON records full configuration settings,
batch-best formulas, per-epoch initial/final losses and target-change indicators. CSV traces include evaluation offsets
within each epoch. The summary averages endpoint relative excess MSE over the last two completed epochs and reports
its paired difference from the small-population/low-mutation/mixed baseline; negative differences favor the alternative.
Tests assert budget equality, score freshness, normalized-loss consistency and complete coverage, not a preferred winner.

```powershell
dotnet test --project test/HeuristicLib.Tests.Scenarios/HeuristicLib.Tests.Scenarios.csproj --configuration Release --no-restore --filter-method '*FixedConfigurations_ExportPairedRegressionComparison'
```
