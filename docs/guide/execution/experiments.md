# Experiments

Run the same search with several seeds to see how much the result varies. Then change a setting and compare the distributions. A single lucky run can hide a setting that usually performs poorly.

An experiment combines **configurations**, **problems** and **repetitions**. Each combination is one **trial** with its own algorithm run. A [parameter grid](#explore-a-parameter-grid) describes which configurations to try. Each combination of settings in that grid is a **parameter candidate**.

## Repeat a configuration

Import `HEAL.HeuristicLib.Experiments` for the experiment extensions.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-repeat{csharp}

`RunToCompletion` and `RunToCompletionAsync` return an `ImmutableArray` of `(Trial, State)` pairs, with the final state from each run. Each trial exposes the problem instance and its zero-based `ProblemPosition`, `ParameterCandidateIndex` and `Repetition`. For a single repeated configuration on one problem, only `Repetition` varies. Record the seed, problem order, experiment settings and trial positions to reproduce a trial.

Summarize the distribution across repetitions.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-summary{csharp}

The examples on this page run a genetic algorithm on the four-dimensional Rastrigin function with a population of 100, 100 generations, a uniform arithmetic crossover with `Alpha = 0.7` and a Gaussian mutator with positions and strength `0.2` and `0.15`. Twenty repetitions with seed `999` print:

```text
trials:  20
best:    0.0004
median:  0.0033
worst:   2.9861
reached below 0.01: 11 of 20
```

The spread is the finding. Eleven trials come within `0.01` of the optimum, while seven of twenty stop near `0.995`, the nearest local minimum, one near `1.99` and one near `2.99`, so quoting either end alone would misdescribe this configuration. Retain the seed and trial positions so you can reproduce an unusual run.

## Explore a parameter grid

In this example, **3 population sizes × 2 mutation rates × 5 repetitions = 30 trials** on one problem. Each cell in the [results](#grid-results) represents five independent runs.

Start with `AsParameterGrid()` and add a dimension with `VaryBy` for each setting. Choose how to specify it.

- A **typed descriptor** checks the value type at compile time.
- A [parameter path](/guide/fundamentals/configurations#settings-by-path) such as `"MutationRate"` or `"Mutator.MutationStrength"` reaches inherited and nested settings. You can also compose the path from descriptors. Each name must identify exactly one parameter. Changing a child affects every reference to it in the prototype.
- A **typed lambda** sets several related values together.

Every dimension requires at least one value. An empty list throws `ArgumentException`.

::: details How numeric values and fractions are interpreted
Numbers convert when nothing is lost, so `[0, 1]` fits a real parameter. A `CountOrFraction` such as `"Mutator.Positions"` takes integers as counts and real numbers as fractions. C# makes `[1, 0.5]` a list of real numbers, where `1` is the fraction `1.0`. To mix counts and fractions, pass the descriptor or the composed path, or state the type with `VaryBy<CountOrFraction>`.
:::

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-grid{csharp}

The last dimension varies fastest. Dimensions are applied in the order they were added, so the lambda can derive the elite count from the population size chosen earlier.

`trial.Settings` holds the path, descriptor and value of each descriptor and path dimension in declaration order, with a descriptor reported under its name and a path under its text, written as `Algorithms[0]` even when given as `Algorithms[00]`. Each path appears once at its first declaration and reads its descriptor and value from the resulting algorithm configuration, where a later dimension may have replaced the configuration that declares it.

Vary a configuration before the settings inside it, such as `"Mutator"` before `"Mutator.MutationStrength"`. In the other order, the second dimension discards what the first one set. Lambda dimensions contribute no labels.

### Compare the cells {#grid-results}

Group by typed settings and compare the distribution within each group. `BestOf` reads the best quality in a final population as in the repetition example.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-grid-summary{csharp}

With the same seed, the grid prints:

```text
population  mutation   median      best
        50       0.1   1.0418    0.0009
        50       0.3   0.9950    0.0000
       100       0.1   0.9983    0.0015
       100       0.3   0.0001    0.0000
       200       0.1   0.0009    0.0006
       200       0.3   0.0000    0.0000
```

<script setup>
import BatchBudget from "../../.vitepress/theme/figures/BatchBudget.vue";
import grid from "../../.vitepress/figures/experiments-grid";
</script>

<ExperimentGrid v-bind="grid">

Every trial of the grid. The heatmap shows the median of each configuration and the dot plot its five trials. With a population of 200 four of five trials come within `0.002` of the optimum for either mutation rate. The fifth stops near `0.995`, the nearest local minimum.

</ExperimentGrid>

Read the median column, not the best column, to judge typical performance. The best column describes a single trial: with a population of 50 and mutation rate `0.3`, one trial comes within `0.00003` of the optimum while the median stops at `0.995`. With a population of 50 the median stops near `1` for both mutation rates, and with a population of 200 it comes close to the optimum for both. With a population of 100 the rate seems to decide: the median is `0.998` with rate `0.1` and `0.0001` with rate `0.3`. The trials behind it are less clear. Two of five come close to the optimum with rate `0.1` and three of five with rate `0.3`. Five trials per configuration are too few to rank the two rates, so add repetitions before drawing that conclusion.

## Combine grids

A grid with no dimensions yields its prototype as its only parameter candidate. `Experiment.Create(grid)` sets up one repetition per parameter candidate and problem by default. To combine grids and set the repetition count, use `Experiment.Create([gridA, gridB], repetitions: 5)`. The experiment numbers parameter candidates continuously across the supplied grids. `Experiment.Create` requires at least one grid.

For configurations generated by a script, give each configuration its own grid with `Experiment.Create([.. configurations.Select(configuration => configuration.AsParameterGrid())])`. Equal parameter candidates at different indexes still produce separate trials. Grouping by parameter values pools those trials.

To inspect a grid, read its `Prototype` and `Dimensions`. Each dimension reports its path, the parameter the prototype declares and its values in declaration order, and a lambda dimension reports a null path and parameter. A path varied twice appears as two dimensions, while `trial.Settings` lists it once. An experiment lists its grids in supplied order through `Grids`.

## Search settings with an algorithm {#tune-a-configuration}

A grid tries every combination you list. To search ranges of settings instead, make the configuration **tunable** and let another algorithm search for the best values.

::: warning Experimental
`Tunable` is in the Experimental package, whose API may change between prereleases. Add it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-imports{csharp}

Start with `AsTunable()` and name each setting with `VaryBy`, by path or descriptor as in a grid. A `ParameterRange` states the values to search:

- `Between` searches an interval of integers or real numbers.
- `LogBetween` searches an interval by order of magnitude, which suits settings such as a mutation strength.
- `OneOf` chooses from listed values, such as several mutators.

`AsProblem` turns the tunable into an optimization problem. You supply the score of one configuration. Here it is the best quality that one run of the algorithm reaches. Pass the cancellation token on to that run, so that [canceling](/guide/execution/running-algorithms#cancel) the search also cancels the run it is scoring.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable{csharp}

A `Tunable` is not an algorithm itself. `Decode` returns the configured algorithm for a candidate of the search, with the type you started from.

Any algorithm that fits the search space can solve this problem. A candidate has a real part and an integer part, so the search space combines one operator for each. A single run is a noisy score, so the evaluator repeats each one five times and takes the median.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-run{csharp}

The search keeps the settings that scored best, which favors lucky scores. Check the result with a seed the search did not use:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-check{csharp}

```text
mutation rate 0.58, strength 0.01, elites 4
median before: 0.0033
median after:  0.0000
```

Each score costs whole runs of the algorithm. This small search already takes about 200 of them. Another seed may find different settings that do about as well.

### Tune an operator

Operators are configurations too, so you can tune one on its own. The score decides what makes an operator good. This one puts the mutator into the algorithm and runs it. The tuner from above works unchanged.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-operator{csharp}

A score that looks only at the operator's direct output can mislead. The average quality of the mutated candidates, for example, can favor a mutator that changes almost nothing.

## Compare problems and control random streams

Pass a problem list to `CreateRun`, for example `experiment.CreateRun([rastrigin10, rastrigin20], random, [best])`. For different problem types with the same candidate and search space, hold the problems as an `IReadOnlyList<IProblem<TCandidate, TSearchSpace>>`. Trials are ordered by problem, parameter candidate and repetition. `run.Trials.GroupBy(trial => (trial.ProblemPosition, trial.ParameterCandidateIndex))` groups repetitions for each parameter candidate and problem.

By default, all parameter candidates start from the same random stream for a given problem and repetition. Each trial still receives a separate generator, so its draws cannot advance another trial's generator. Choose independent starting streams with `experiment with { ShareRandomStreamsAcrossParameterCandidates = false }`. In that mode the fork also includes the parameter candidate index. With the same seed and settings, sequential and concurrent execution assign the same streams to the same trial positions.

## Control concurrency

Create an explicit run when you want to process trials as they finish.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-concurrency{csharp}

`maxDegreeOfParallelism` caps how many trials run at once, with the meaning of `ParallelOptions.MaxDegreeOfParallelism` in .NET. The default, 1, finishes each trial before it starts the next, in trial order. A larger value caps how many trials are active at once, without guaranteeing any order. -1 lets the runtime decide, and an experiment then runs one trial per processor core, as `Parallel.ForEachAsync` and scikit-learn's `n_jobs=-1` do. Other values throw an `ArgumentOutOfRangeException`. Problems and operators that process a batch item by item have a `MaxDegreeOfParallelism` property with the same meaning. Trials and batch items share the processor cores, so usually only one of the two should run in parallel. [Run batches in parallel](/guide/execution/running-algorithms#run-batches-in-parallel) says which to choose. None of these settings reserves or creates dedicated threads. They only limit overlap, and the runtime decides which threads run the work. Limit it when evaluation is CPU heavy or uses a constrained external resource.

## Pause or cancel an experiment

An experiment run pauses and cancels like an [algorithm run](/guide/execution/running-algorithms#stop-pause-or-cancel-a-run). Call `RequestPause` on the experiment run or leave the loop over its stream. The experiment starts no further trial and waits until each active trial delivers the state of its current iteration. Those trials and the experiment are then `Paused`, and the trials not yet started stay `Ready`. The next `Stream`, `StartTrials` or `Complete` continues the paused trials and then starts the others:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-pause{csharp}

The token passed to `CreateRun` reaches every trial. Canceling it abandons the active iterations and leaves those trials, any paused ones and the experiment `Canceled`. `RunToCompletion` and the other one-call methods pass their token to the run they create. They offer no pause, so create the run yourself to pause it.

Leaving the loop waits for the active iterations to finish. Cancel the token to end an iteration that never finishes. A token passed to `WithCancellation` pauses the experiment the same way and then throws. Trials run ahead of your loop, so both drop the states you have not read yet, and the trials continue after them. Use `RequestPause` to receive every state. When several requests apply, they take effect in the same order as for [an algorithm run](/guide/execution/running-algorithms#several-requests-at-once).

`StartTrials` and `Complete` offer no pause. A request while they run has no effect, just as a request while no stream is active. A pause requested on a trial's own run keeps that trial paused under `Stream`, and the experiment pauses once the other trials end. Under `StartTrials` and `Complete` the trial continues.

## Run lifecycle

An experiment run is returned in `Ready` with one independent algorithm run per trial. Its `LifecycleState` is `Ready`, `Running`, `Paused`, `Completed`, `Canceled` or `Failed`, as for an algorithm run. Starting a trial run directly prevents scheduling through the experiment, also after you requested its stream or paused it.

`CreateRun` decodes the parameter candidates and applies the supplied substitutions once per parameter candidate. It validates the resulting configurations on each problem and checks that each trial's run can hold the supplied analyzers. A decoding failure throws `InvalidOperationException` with the parameter candidate index. A substitution, validation or analysis check failure identifies the problem, parameter candidate and repetition in `ExperimentTrialException`. When several trials share the failed operation, the exception identifies the first affected trial. Pass `validate: false` to `CreateRun`, `RunStreaming`, `RunAsTasks`, `RunToCompletionAsync` or `RunToCompletion` to skip configuration validation. Executors are constructed when execution starts.

`Stream` resolves the executors of all trials before you read it. The experiment is reserved when you first read the stream, and each trial when it starts. A stream you never read leaves the experiment and its trials as they were, except trials whose setup failed. `StartTrials` also resolves the executors first, then returns without waiting for any trial, because trials run on the thread pool. Only one `Stream`, `StartTrials` or `Complete` call can run the experiment at a time.

A failed trial leaves the other trials available to finish. The experiment keeps the failures, also across a pause, and reports them in trial order when it ends: the stream throws an `AggregateException` after the last state, `Complete` throws one, and the experiment is `Failed`. With `StartTrials`, each failed trial's task throws an `ExperimentTrialException`. When the token is canceled, the stream and `Complete` throw an `OperationCanceledException`, and `StartTrials` cancels the tasks of active and queued trials, even if a trial throws during cleanup. A failed or canceled experiment cannot continue.

Supply an initial state only when the experiment starts. Every trial starts from it, also a trial that starts after a pause. A completed experiment streams nothing, and `StartTrials` and `Complete` return its final states again.

## Design a useful comparison

1. Choose a budget that reflects comparable work.
2. Define the seed schedule before looking at results.
3. Repeat every configuration on the same problem instances.
4. Keep all outcomes, including unsuccessful runs and runs with ordinary results.
5. Summarize effect size and spread alongside a central value.

Parameter search can overfit benchmark instances. Keep separate instances for final evaluation when conclusions will guide a real deployment.

## Add analysis

The analyzers of [Analysis of algorithm runs](/guide/execution/observability-and-analysis) work in an experiment. Pass them in the substitutions list of `experiment.CreateRun(problem, random, [analyzer])`. They apply after variation, so a default-selecting analyzer observes whichever evaluator each parameter candidate configures. `trial.Algorithm` is the configuration produced by the grid, `trial.Run.Algorithm` adds the substitutions, and `trial.Run.Result(analyzer)` reads the trial's own result.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-analyzed-grid{csharp}

The example repeats each parameter candidate five times and groups the trials by `ParameterCandidateIndex`. For each trial it reads the best objective found within the same budget of 16 evaluations, because a larger population spends more evaluations per generation and would otherwise be compared on more work. It then reports the median and the range over the repetitions, so a difference between parameter candidates can be judged against the spread between seeds.

### Compare at a batch boundary

Each algorithm runs four generations with one evaluated batch per generation. The analyzer sees a batch only when it finishes. Choose a budget where both configurations finish a batch.

<BatchBudget>

The vertical line marks the budget. At 12 evaluations the smaller batches fit three times, while only one larger batch fits. Move the line to 16 to compare four small batches with two large ones.

</BatchBudget>

The last completed batch sets the cutoff. The most recent improvement can be earlier. The example uses a small budget to run quickly. Choose one that matches the work you want to compare.

### Attach analysis to a varied configuration

Grid variation creates new configurations, so a source named on the prototype matches only a parameter candidate that retains its target. A source named on the prototype root, such as `algorithm.Iterations`, matches the original in `algorithm.Repeat(n)`. A source named on the prototype or on a child the grid replaces fails placement when its target is absent. Use default selections on grids or name a child shared by the parameter candidates.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-experiment-setup{csharp}

Analysis already attached to a configuration remains available when a parameter candidate keeps the observing wrapper.

Continue to [advanced concepts](../advanced) to change and inspect a search. Explore [data and machine learning](/guide/domains/data-and-machine-learning) to evaluate predictors or [compare algorithms](/examples/compare-algorithms) to apply the same budget across searches.
