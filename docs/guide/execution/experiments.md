# Experiments

Each **trial** runs one configuration on one problem for one repetition. Repeat to measure variability. Use a [grid](#explore-a-parameter-grid) to compare combinations of settings, called **parameter candidates**.

## Repeat a configuration

Import `HEAL.HeuristicLib.Experiments` and call `algorithm.Repeat(20)`. [Download the complete recipe](/examples/cookbook#repeat-a-search).

`RunToCompletion` and `RunToCompletionAsync` return an `ImmutableArray` of `(Trial, State)` pairs. Save the seed, settings, problem order and zero-based trial coordinates (`ProblemPosition`, `ParameterCandidateIndex`, `Repetition`) to reproduce a result.

The cookbook runs the four-dimensional Rastrigin problem 20 times with seed `999`.

```text
trials:  20
best:    0.0003
median:  0.0068
worst:   1.9929
reached below 0.01: 12 of 20
```

Eight trials missed the target. Seven stopped near the local minimum at 0.995. The best score alone hides this risk.

## Explore a parameter grid

Three population sizes × two mutation rates × five repetitions give **30 trials** on one problem. [Run the grid](/examples/cookbook#compare-settings).

Call `AsParameterGrid()`, then `VaryBy` for each dimension. Supply at least one value per dimension or expect `ArgumentException`.

- A **typed descriptor** checks the value type at compile time.
- A [parameter path](../fundamentals/configurations#settings-by-path) such as `"Mutator.MutationStrength"` reaches inherited or nested settings. Each name must resolve uniquely. Changes affect all references to a shared child.
- A **typed lambda** sets several related values together.

::: details How numeric values and fractions are interpreted
Lossless conversions work. For `CountOrFraction`, integers are counts and real numbers are fractions. C# infers `[1, 0.5]` as doubles, making `1` mean 100%. To mix counts and fractions use a descriptor, composed path or `VaryBy<CountOrFraction>`.
:::

Dimensions apply in declaration order. The last varies fastest. Set `Mutator` before `Mutator.MutationStrength` so replacing the mutator does not discard the strength. `Elites = 0.05` needs no lambda to follow the population size, because the share is taken from the `PopulationSize` of each trial. It keeps 3, 5 and 10 elites for 50, 100 and 200 candidates.

::: details How trial labels work
`trial.Settings` lists each path once, in first declaration order, with the descriptor and value from the final configuration. Descriptors use their names, paths use normalized text (`Algorithms[00]` becomes `Algorithms[0]`), and lambdas produce no labels.
:::

### Compare the cells {#grid-results}

Group trials by population size and mutation rate. Compare the median final score with the best score in each group.

```text
population  mutation   median      best
        50       0.1   2.0013    0.0016
        50       0.3   1.9900    0.0000
       100       0.1   0.9953    0.0024
       100       0.3   0.9950    0.0000
       200       0.1   0.0001    0.0001
       200       0.3   0.0000    0.0000
```

<script setup>
import BatchBudget from "../../.vitepress/theme/figures/BatchBudget.vue";
import grid from "../../.vitepress/figures/experiments-grid";
</script>

<ExperimentGrid v-bind="grid">

Each dot represents one trial. With 200 candidates, nine of ten trials finish within 0.002 of the optimum.

</ExperimentGrid>

At population 100 both medians lie at the local minimum near 0.995, yet two of five trials at each rate came close to the optimum. One more such trial would have moved a median close to zero. Repeat more often before ranking the rates.

## Combine grids

`Experiment.Create([gridA, gridB], repetitions: 5)` numbers parameter candidates across grids. Supply at least one grid. The default is one repetition per problem and parameter candidate.

A zero-dimensional grid yields just its prototype. For a script-generated list, use `Experiment.Create([.. configurations.Select(c => c.AsParameterGrid())])`. Equal candidates at different indices run separately but group together by value.

Inspect `Grids`, then `Prototype` and `Dimensions`. Dimensions retain declaration order, including repeated paths. Lambda dimensions have null paths and parameters.

## Load a grid from a file

A JSON file can hold the grids, the repetitions and the seed of an experiment. [Loading experiment grids](/guide/configuration/grids) shows the file and the program that runs it.

## Search settings with an algorithm {#tune-a-configuration}

<span id="tune-an-operator"></span>

For large ranges, [tune an algorithm or operator](/examples/tune-settings) with a second search. This requires the Experimental package. Each score costs several inner runs, so check the winner on fresh seeds.

## Compare problems and control random streams

Pass `experiment.CreateRun([rastrigin10, rastrigin20], random, [best])`. Different problem types can share an `IReadOnlyList<IProblem<TCandidate, TSearchSpace>>`. Trials are ordered by problem, parameter candidate and repetition. Group by the first two to compare repetitions.

For each problem and repetition, configurations get separate generators starting from the same stream. Set `ShareRandomStreamsAcrossParameterCandidates = false` to include the parameter candidate index in each fork. Scheduling never changes the assigned streams.

## Control concurrency

With `var experiment = algorithm.Repeat(20);`, start trials on an explicit run to process them as they finish.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-concurrency{csharp}

`maxDegreeOfParallelism` limits concurrent trials. The default `1` preserves trial order. Larger limits allow out-of-order completion. `-1` allows one trial per processor core. Other values throw `ArgumentOutOfRangeException`. Trials and [batch items](./running-algorithms#run-batches-in-parallel) share cores, so usually parallelize just one level.

## Monitor trial progress

Use `Stream` when you need every iteration state or want to pause the experiment. Workers keep running while you read, so unread states can accumulate without a fixed limit. Limiting concurrent trials does not bound that queue.

For a dashboard that can skip intermediate values, use `StartTrials` with `TraceRetention.LatestOnly()`. This example computes the minimum objective value in each generation and retains just the latest minimum and iteration number per trial. It refreshes the display whenever a trial finishes. A dashboard can read the same traces on a timer.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-monitor-trials{csharp}

`Latest` is null until a trial records its first observation. Each reading pairs a value with its own iteration number. Trials can be at different iterations when you read them. When the whole search state is enough, read `trial.Run.LastState` without an analyzer.

## Pause or cancel an experiment

During `Stream`, call `RequestPause()` to stop scheduling new trials and receive each active iteration’s final state. Active trials pause. Queued trials stay `Ready`. Resume with `Stream`, `StartTrials` or `Complete`.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-pause{csharp}

Leaving the loop also waits for active iterations but drops unread states. `WithCancellation` does the same and throws. To interrupt an iteration, cancel the `CreateRun` token. This cancels the experiment, including paused trials. One-call methods forward their token and cannot pause.

::: details Concurrent requests and individual trials
Pause requests outside streaming have no effect. Under `Stream`, pausing one trial lets the others finish before the experiment pauses. `StartTrials` and `Complete` continue that trial. [Run request priority](./running-algorithms#several-requests-at-once) applies.
:::

## Run lifecycle

`CreateRun` returns a `Ready` experiment with one run per trial. Supply an initial state only at startup. It applies to every trial, including those started after a pause.

Let the experiment start its trials. If you start a trial directly before the experiment starts, even after requesting a stream but before its first read, the experiment throws `InvalidOperationException` on startup. If you start a waiting trial directly while the experiment is running or paused, the experiment records a failure for that trial when its turn comes.

::: details Setup, scheduling and failures
`CreateRun` decodes and substitutes once per parameter candidate, validates each problem pairing and checks analyzer placement. `validate: false` skips configuration validation. Decoding errors raise `InvalidOperationException` with the candidate index. Other setup failures raise `ExperimentTrialException` for the first affected trial.

`Stream` and `StartTrials` resolve all executors first. The first stream read reserves the experiment. Trials are reserved on start. Only one consumer can run the experiment. `StartTrials` returns immediately with thread-pool tasks.

A failed trial leaves other trials free to finish. Failures survive pauses. `Stream` and `Complete` throw `AggregateException` in trial order at the end. `StartTrials` reports `ExperimentTrialException` per failed task. Cancellation takes precedence over cleanup failures, cancels active and queued tasks and raises `OperationCanceledException` for stream or completion callers. After a cancellation, `trial.Run.LastState` still holds the last state of each trial that yielded one, and `trial.Run.Failure` the exception of a trial whose run failed.

Failed and canceled experiments cannot resume. Completed experiments stream nothing and return their final states again from `StartTrials` or `Complete`.
:::

## Design a useful comparison

Fix the budget, seeds and problem instances before comparing configurations. Include failed trials. Report effect size, typical outcome and spread. Reserve separate instances for final evaluation.

## Add analysis

Pass [analyzers](./observability-and-analysis) to `experiment.CreateRun(problem, random, [analyzer])`. `trial.Algorithm` holds the grid configuration. `trial.Run.Algorithm` includes substitutions applied after variation. Read results with `trial.Run.Result(analyzer)`.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-analyzed-grid{csharp}

Group five repetitions by `ParameterCandidateIndex` and report the median and range at 16 evaluations. Larger populations use more evaluations per generation.

### Compare at a batch boundary

The analyzer only sees completed batches.

<BatchBudget>

The vertical line marks the budget. At 12 evaluations the smaller batches fit three times, while only one larger batch fits. Move the line to 16 to compare four small batches with two large ones.

</BatchBudget>

The last completed batch sets the cutoff, even if the last improvement came earlier.

### Attach analysis to a varied configuration

Named sources require the same target object. `algorithm.Iterations` works with `algorithm.Repeat(n)` but fails if variation replaces the root. For grids, use default selection or target a shared child.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-experiment-setup{csharp}

Analysis already attached to a configuration remains available when a parameter candidate keeps the observing wrapper.

Continue to [advanced concepts](../advanced) to change or inspect a search.
