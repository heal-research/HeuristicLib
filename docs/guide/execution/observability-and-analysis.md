# Analysis of algorithm runs

Choose what to observe, when to measure it and which results to keep.

## Choose the right tool

<AnalysisChoice>

Use [wrappers](/extend/writing-wrappers) to change behavior. Use inspection to measure work without changing inputs or outputs.

</AnalysisChoice>

Budgets can stop a run based on measurements. [Adaptation](../fundamentals/operator-composition#adaptable-parameters) remains a declared child of the operator inside any inspection wrappers.

## Best-so-far analysis {#a-first-analyzer}

To record each improvement, attach `Analyzer.BestSoFar<RealVector>()` when creating the run. [Download the working example](/examples/cookbook#record-improvements).

- The **source** reports an event, such as an evaluator invocation or a yielded state.
- The **analyzer** specifies what to record or compute from those events.
- The **run** owns the data. Retrieve it with `run.Result(analyzer)`.

### Follow one evaluation

`CreateRun` uses [substitution](../fundamentals/configurations#rewriting-a-graph-with-substitute) to wrap the evaluator before execution.

<ObservationFlow>

Counting finishes before recording, so each improvement includes the batch that produced it. Other batches still advance the count.

</ObservationFlow>

Reuse the analyzer across runs to obtain independent curves.

### Choose what to measure

- **Convergence.** Read the best objective reached at several evaluation budgets. [Quality curves](/guide/getting-started#record-a-quality-curve)
- **Operator behavior.** Count and time mutation calls, and record how many offspring each call returns. [Count, time and observe an operator](#count-time-and-observe-an-operator)
- **Differences across trials.** Compare the median and spread of objective values over repeat runs at a common evaluation budget. [Add analysis to an experiment](/guide/execution/experiments#add-analysis)

Check [when results become available](./running-algorithms#read-run-bound-results).

## Observation sources and clocks {#choose-a-boundary-and-a-clock}

### Choose a boundary

An observation source specifies **where** to listen. Creating the source alone installs nothing.

| Question                             | Source                              | One observation                                           |
| ------------------------------------ | ----------------------------------- | --------------------------------------------------------- |
| What did the evaluator return?       | `algorithm.Evaluator.Invocations`   | One successful call, including the whole batch            |
| Which population reached the caller? | `algorithm.Iterations`              | One yielded state, after interceptors have transformed it |
| Did the cache avoid work?            | The inner evaluator's `Invocations` | A call that reached the evaluator on a cache miss         |

Select the [actual configuration instance](/guide/fundamentals/configurations#the-configuration-graph) that will execute. Matching uses reference identity. A nested algorithm has its own iteration source, and an operator that implements several operations exposes a source on each operation's typed view. An unused configuration produces no observations.

### Put two traces on the same axis

A clock specifies **when** a value was recorded. For example, a best-so-far trace updates as batches finish, while population quality changes as the algorithm yields states. To compare them, give both traces the same `evaluations.Clock` and count candidates at the evaluator.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-boundary-and-clock{csharp}

The order in `substitutions` matters. Later wrappers sit [closer to the target](/guide/fundamentals/configurations#what-substitute-guarantees). For a successful batch of four candidates with the count at 12 before the call:

- **Analyzer first, counter last.** The count advances to 16 before the analyzer reads it.
- **Counter first, analyzer last.** The analyzer reads 12, then the outer counter advances to 16.
- **No counting wrapper.** A new counter stays at zero. Reading its clock installs nothing.

Place the counting or timing wrapper once, after all analyzers that need the updated reading. Pass that list to `CreateRun` or apply it ahead of time with `Substitute`.

### Decide what counts as work

| Placement                                        | Unit                                     |
| ------------------------------------------------ | ---------------------------------------- |
| `algorithm.Calls.Counting(counter)`              | Started algorithm calls                  |
| `algorithm.Iterations.Counting(counter)`         | Yielded states                           |
| `source.Invocations.Counting(counter)`           | Successful operator calls                |
| `source.Invocations.CountingCandidates(counter)` | Candidates processed by successful calls |

On a caching evaluator, count at the outer boundary for requests or at the inner boundary for cache misses. An operation without candidate work rejects `CountingCandidates` when you create the substitution. Count its calls instead.

`Clock.Elapsed` counts active execution, including deferred construction and calls in progress. It excludes initial construction, pauses and consumer work. Direct scope execution leaves elapsed time at zero. Use `algorithm.Timed(duration)` and `duration.Clock` there.

### Read a trace while a run is active

To show results in a program outside your application, [publish them as tables](./published-results).

For live progress, get `var result = run.Result(trace);` once per run before the loop. Read `result.SampleCount` or `result.Latest` without copying the history. Before the first entry, `Latest` is null. Read the value and its clock readings from the same entry so they stay together even if another observation arrives.

Use `Snapshot()` when you need a stable copy of the retained history. Project that snapshot with `By(clock)` to read one axis at a time. For a dashboard, you can [monitor the latest value per trial](./experiments#monitor-trial-progress).

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-snapshot{csharp}

With `clocks: [evaluations.Clock, Clock.Elapsed]`, project the same snapshot with `snapshot.By(Clock.Elapsed)`. Each projection copies data. Empty snapshots retain their axes. Concurrent recordings can read clocks at different instants.

::: details How does a clock select a column?
`TraceEntry.At(clock)` and `BestSoFarPoint.At(clock)` select the column of an equal clock. Passing the same clock twice gives one column. Two counters give separate columns.

- Repeated reads of `counter.Clock` are equal. A new `ElapsedClock()` also matches `Clock.Elapsed`.
- Keep the original instance of a class clock without an equality override, such as an epoch clock. It matches by reference.
- An unselected clock throws `InvalidOperationException`.

:::

## Traces and retention

`TracePopulationQuality` records the current best, median, and worst of each observation's objective vectors, such as those of a yielded population. Use `TracePopulationCandidates` for population candidates.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-retention{csharp}

Suppose a trace records the number of distinct candidates in each population. Switch retention policies to see which entries remain after seven observations.

<script setup>
import TraceRetention from "../../.vitepress/theme/figures/TraceRetention.vue";
</script>

<TraceRetention>

All seven observations reach the trace. `OnChange` keeps the first value and each change by equality, including increases. `EveryNth(2)` keeps only observations 2, 4 and 6. `LatestOnly` replaces its previous entry each time.

</TraceRetention>

Retention controls **storage**. The trace function still computes each value, so best-so-far can detect an improvement between stored entries. With `TraceRetention.EveryObservation()`, best-so-far records one point per non-empty batch, even if the best value stays the same.

`EveryNth(10)` starts at observation 10 and adds no special first or last point. Only `LatestOnly` discards previously saved entries. Retention policies are immutable. Each result tracks its own progress, so you can reuse a policy across traces and runs.

### Custom traces

`Analyzer.Trace` reads one value from each observation of a source through a function:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-custom-traces{csharp}

Observation records expose invocation inputs, outputs, problem and search space. For example, `CrossoverObservation<TCandidate>` holds `Parents` and `Offspring`. Each `ValueArray<T>` freezes batch membership but retains live candidate references.

Rank with `Best` or `BestMedianWorst` using `observation.Problem.Objective` for each invocation. Use `MinMeanMax` for numeric values.

## Accumulating analyzers

`source.Aggregate(create, update)` builds one mutable summary per run. Updates are serialized. Read `run.Result(summary).Value` after completion. During the run, copy what you need between two updates with `run.Result(summary).Read(state => ...)`.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-accumulating-analyzer{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-summary-state{csharp}

The summary spans cycle turns. Share counters or durations only. Resolving a shared analyzer directly creates a separate result that receives no recordings. Clocks and retention apply to traces. For mixed sources, [combine observation types](/extend/observations-and-clocks#an-analyzer-over-several-observation-types).

## Evaluator selection for best-so-far analysis {#best-so-far-selection-and-placement}

`Analyzer.BestSoFar` keeps the best candidate across evaluator observations and records only improvements by default. Each point retains its candidate directly and gives `Evaluations`, `Value` and `Candidate`.

`Analyzer.BestSoFar<TCandidate>()` selects the innermost evaluators of that candidate type, including those in refiners. This counts cache misses. To restrict placement use `Analyzer.BestSoFar(evaluator)` or `evaluator.Counted(best.Evaluations, OperatorCountMetric.Candidates).Observed(best)`. Add `clocks: [Clock.Elapsed]` for `point.At(Clock.Elapsed)`.

### Keep a best-so-far of your own

A best-so-far object keeps the running best across observations inside a custom trace. `BestSoFar` keeps an objective vector, and `BestSoFar<T>` keeps a value ranked by its selected objective vector. Supply a state factory so every run creates a separate accumulator:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-best-so-far{csharp}

The first directions a best-so-far accumulator receives fix its ordering. Other directions or dimensionality throw. Ready-made traces create their accumulation state per run. State deliberately captured by a caller's own delegate remains the caller's responsibility.

### Combine several sources in one trace

To collect several sources of one observation type into one accumulator and result sink, create one combined trace:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-combined-trace{csharp}

Attach `combined` to the enclosing algorithm to collect several sources into one result within each run. Reusing the analyzer in another run creates a separate result.

A combined trace observes each boundary once. Giving it the same source twice records each invocation once. The sources of different operations of one operator observe different boundaries, and each is recorded.

## Count, time and observe an operator

`CreateRun` or `Substitute` applies counting and timing substitutions alongside observation callbacks:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-analyzers{csharp}

In one substitution list, later wrappers sit closer to the mutator. Here `Observe(Count(Time(mutator)))` times the call, counts successful returns, then notifies the observer. Put timing first to include callback time. Failed calls still consume time.

`Counting`, `CountingCandidates` and `Timing` return substitutions. `Counted` and `Timed` wrap directly. For candidate counts pass `OperatorCountMetric.Candidates` to `Counted`. Retrieve a `Counter` or `Duration` accumulator with `run.Result`.

### Share accounting with a terminator

A count terminator holds the counter whose result it reads. Place a counting wrapper for that counter so successful calls update the same run-bound result:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-shared-accounting{csharp}

The root terminator stops after two successful mutations. Read `run.Result(mutations)` for the count. An inner terminator stops only its stream. An unattached counter stays at zero. Nonpositive limits trigger at the first check for nonnegative accumulators.

When the algorithm carries a budget, name the targets of an analyzer from the configuration you pass to `CreateRun`, as [Configurations](/guide/fundamentals/configurations#substituting-for-one-run) states.

## Select configurations by properties or names

`Substitute` places a wrapper wherever a selection matches, as [Configurations](/guide/fundamentals/configurations#select-by-type-or-predicate) describes. Select by the type of the lambda's parameter to wrap every configuration of a role:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-type-selection{csharp}

Pass a predicate before the replacement to select by properties. Combine conditions with `&&`, `||` and `!`:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-predicate-selection{csharp}

Apply the type selection with `algorithm.Substitute(counting)` and the predicate selection with `algorithm.Substitute(smallMutations)`, and read the counter through the run. [Configurations](/guide/fundamentals/configurations#rewriting-a-graph-with-substitute) states what a selection reaches, when it matches nothing and which order substitutions apply in.

### Select by name

Name a configured operator through `.Named(name)` and select that boundary explicitly:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-named-selection{csharp}

`.Named(name)` is in `HEAL.HeuristicLib.Composition` and works for algorithms and operators. The receiver’s type selects the operation. Alternatives include `NamedOperator.Create(child, name)`, `NamedAlgorithm.Create(child, name)` and implementing `INamedConfiguration`.

Names match all exact, case-sensitive occurrences, even across separately built configurations. A name selects the wrapper. Role selection may match both wrapper and child. Naming changes neither sharing nor caller paths. Access concrete properties on the child.

## Cycles and turns

`Iteration` restarts at 1 on each algorithm call, even with a reused executor. An iteration clock continues across calls.

Observe each cycle turn through the inner algorithm’s `Calls`. Even an empty call reports `Started` followed by `Completed`, `Failed` or `Stopped`.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-cycle{csharp}

Here `exploitation` yields `(1, 1), (1, 2), (2, 1), (2, 2)` as (call, iteration). `Started` sees the previous count. States and end events see the updated count. Calls carry no cycle or slot index.

## Multi-objective ranking

Single-objective traces use the observed problem's objective comparer automatically. A multi-objective problem without a total order cannot supply a unique best, median, or worst. Ranking throws when first required, even for a singleton batch. There is no implicit lexicographic fallback.

Select an objective comparer explicitly when the trace needs a total order:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-lexicographic{csharp}

An `IComparer<ObjectiveVector>` changes only this trace’s rankings. `ObjectiveDirections.GetRequiredTotalOrder()` retrieves the problem’s own order. A missing order fails when an observation is ranked.

To follow progress by dominance instead of imposing an order, measure the accumulated front. [Track progress toward the front](/examples/multi-objective#track-progress-toward-the-front) traces its hypervolume with the Experimental package.

## Saved algorithms

A best-so-far analyzer that you place with `Substitute` is [saved with the algorithm](/guide/configuration/persistence#save-an-analysis-with-the-search). A trace, an aggregate or a callback holds a function, so attach it after loading.

## Experiments

An experiment runs the parameter candidates of its grids on each problem and repetition. Pass the same analyzers in the list of its `CreateRun` and read each trial's result through `trial.Run.Result(analyzer)`. [Experiments](/guide/execution/experiments#add-analysis) shows how placement works when parameter candidates vary.

## Observations and clocks of your own

An analyzer that combines several observation types, or a clock that reads something other than iterations, evaluations or elapsed time, is written against the same contracts the built-in ones use. [Observations and clocks](/extend/observations-and-clocks) shows both.

## Sources and `IObservable<T>`

Sources stay idle until `Substitute` places a trace or callback. HeuristicLib does not implement `IObservable<T>`. Forward observations to an Rx subject with a callback.

```csharp
var subject = new Subject<CrossoverObservation<RealVector>>();
var feed = crossover.Invocations.Observing(subject.OnNext);
var run = algorithm.CreateRun(problem, random, [feed]);
```

The callback runs on the thread that invoked the operator, inside the wrapped invocation. [Configurations](/guide/fundamentals/configurations#what-substitute-guarantees) covers what a callback means for persisting the configuration and who owns the state it captures.

## Next steps

- [Publish results to other programs](./published-results) lets a web page or a notebook follow a run.
- [Experiments](/guide/execution/experiments) applies analysis to repeated runs and parameter grids.
- [Analyzers and traces](/reference/analyzers) lists every source, analyzer, clock and retention.
- [Writing wrappers](/extend/writing-wrappers) shows complete typed and general wrapper examples and their placement.
