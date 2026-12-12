# Analysis of algorithm runs

Use an analyzer to answer questions about work inside the search loop. For example, how many candidates did the evaluator process before it found the best solution?

## Choose the right tool

An analyzer is one of several ways to see what a run does. Ask these questions in order:

<AnalysisChoice>

The first question that applies picks the tool. [Wrappers](/extend/writing-wrappers) are placed with `Substitute`. Inspection is read by terminators and budgets. [Experiment run creation](/guide/execution/experiments#add-analysis) attaches an analyzer to every trial.

</AnalysisChoice>

Inspection preserves the observed computation while recording its own observations, counts, durations and clocks. Analyzers derive results from those observations. Observation callbacks must preserve the operation's inputs and outputs. Wrappers of your own may change behavior, and explicit algorithm policies such as budgets may read inspection data to decide when to stop. Wrappers forward no controls: a mutator reads its [adaptation](/guide/fundamentals/operator-composition#adaptable-parameters) as a declared node, whichever inspection wrappers surround it.

## Best-so-far analysis {#a-first-analyzer}

Analysis involves three parts:

- An **observation source** is a boundary that reports what happened, such as `algorithm.Evaluator.Invocations` for each evaluated batch or `algorithm.Iterations` for each yielded state.
- An **analyzer** is a configuration that describes what to collect from one or more sources. It holds no data, so one analyzer serves any number of runs.
- A **run result** holds the collected data. `CreateRun` attaches the analyzer to one run, and `run.Result(analyzer)` returns that run's result.

Use a real-vector genetic algorithm, its problem, and a random source from your existing setup. In this example, `Analyzer.BestSoFar<RealVector>()` observes the algorithm's evaluator and records each improvement of the best objective. `run.Result(best)` enumerates the recorded points:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-simple-best{csharp}

### Follow one evaluation

`CreateRun` uses [substitution](/guide/fundamentals/configurations#rewriting-a-graph-with-substitute) to place two wrappers around the evaluator before execution. The run resolves those wrappers along with the evaluator. Step through a successful call below.

<ObservationFlow>

The order matters. The counter updates first, so the recorded point includes the batch that produced the improvement. A batch that makes no improvement still increases the count.

</ObservationFlow>

The analyzer describes the measurement. Its recorder writes to **this run’s result**. Reuse `best` in a second run and the two curves stay independent. The wrappers pass the original objective vectors back to the algorithm. You can also [combine two observation sources in one analyzer](/extend/observations-and-clocks#an-analyzer-over-several-observation-types).

### Choose what to measure

- **Convergence.** Read the best objective reached at several evaluation budgets. [Quality curves](/guide/getting-started#record-a-quality-curve)
- **Operator behavior.** Count and time mutation calls, and record how many offspring each call returns. [Count, time and observe an operator](#count-time-and-observe-an-operator)
- **Differences across trials.** Compare the median and spread of objective values over repeat runs at a common evaluation budget. [Add analysis to an experiment](/guide/execution/experiments#add-analysis)

See [Read run-bound results](/guide/execution/running-algorithms#read-run-bound-results) for when results are available. Use [`Substitute`](/guide/fundamentals/configurations#rewriting-a-graph-with-substitute) to keep an instrumented configuration for later runs.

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

For time, use `duration.Clock` with an explicit timing wrapper or `Clock.Elapsed` for the whole run. The latter counts time spent advancing the algorithm, including a call in progress and any deferred construction during that call. It excludes initial construction, pauses and consumer work. Direct scope execution leaves both `Clock.Elapsed` and `scope.Results.Elapsed` at zero. Use `algorithm.Timed(duration)` there. See [sharing executors](/guide/fundamentals/configurations#sharing-executors) for accumulation across cycle turns.

### Read a trace while a run is active

Read `run.Result(trace).SampleCount` or `Latest` without allocating. Before the first entry, `Latest` is null. Use `Snapshot()` for a stable copy while collection continues. Project that snapshot with `By(clock)` to read one axis at a time.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-snapshot{csharp}

With `clocks: [evaluations.Clock, Clock.Elapsed]`, you can also call `snapshot.By(Clock.Elapsed)` to see the same entries against elapsed time. Each projection allocates a copy. Taking one snapshot keeps the projections consistent. Even an empty snapshot remembers its selected axes. Clocks are read at recording time, so concurrent boundaries have no guarantee of a single atomic timestamp.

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

Each operation has its own observation record, such as `CrossoverObservation<TCandidate>` with `Parents` and `Offspring`, or `EvaluationObservation<TCandidate>` with `Candidates` and `ObjectiveVectors`. It holds the invocation's inputs and outputs and reads the search space and problem at the candidate's interfaces, so it fits every run over the candidate. Each batch is an immutable `ValueArray<T>` snapshot, reusing existing immutable storage where possible, so an observer never sees a later change to a list an operator reuses. The candidates in a batch are live references, not isolated deep copies.

Counting, collecting and single values are plain functions of the observation. Ranking functions such as `Best` and `BestMedianWorst` receive the objective directions they order by, usually the observed invocation's own, `observation.Problem.Objective`, so each invocation is ranked by its own problem. `MinMeanMax` summarizes plain numbers and needs no directions.

## Accumulating analyzers

Some analysis produces one mutable summary rather than a history. Use `source.Aggregate(create, update)` to create plain state for each run and update it from observations. Read the state with `run.Result(summary).Value`. Updates are serialized per run. Reading the state during execution is the state type's concern:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-accumulating-analyzer{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-summary-state{csharp}

Read an accumulating analyzer after the run finishes, as for accumulating results such as a Pareto front or a genealogy graph. Its result spans the whole run, including Cycle turns. Sharing does not narrow the result that recording and `run.Result` use. Share counters and durations, not analyzers: resolving a shared analyzer directly gives a separate result that nothing records into. `Aggregate` and `Trace` read one observation type. To combine different types, such as mutator invocations and algorithm iterations, write [an analyzer over several observation types](/extend/observations-and-clocks#an-analyzer-over-several-observation-types). Clocks and retention apply to trace entries, so they do not apply to a single mutable summary.

## Evaluator selection for best-so-far analysis {#best-so-far-selection-and-placement}

`Analyzer.BestSoFar` keeps the best candidate across evaluator observations and records only improvements by default. Each point retains its candidate directly and gives `Evaluations`, `Value` and `Candidate`.

Without a named evaluator, `Analyzer.BestSoFar<TCandidate>()` observes evaluators of that candidate type holding no such evaluator among their declared descendants. A cache therefore counts misses at its inner evaluator. Evaluators inside refiners count too. For composite evaluations or refinement against another problem, name the intended evaluator with `Analyzer.BestSoFar(evaluator)`. Explicit placement counts inside the observer with `evaluator.Counted(best.Evaluations, OperatorCountMetric.Candidates).Observed(best)`. Time is optional: pass `clocks: [Clock.Elapsed]` and read `point.At(Clock.Elapsed)`.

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

Pass everything in one `CreateRun` substitutions list or one `Substitute` call. [Configurations](/guide/fundamentals/configurations#what-substitute-guarantees) explains how the substitutions of one call combine. All three name the same mutator, and a later entry sits closer to it, so the run calls `Observe(Count(Time(mutator)))`. The timing wrapper finishes first, then the count updates, and the observation callback runs last. Listing the timing substitution, `algorithm.Mutator.Invocations.Timing(timing)`, before `observation` instead would put the observation inside the timed region, so the measured duration would include the callback. Counting updates after success. Timing also records failed calls.

Create counters with `new Counter()` and durations with `new Duration()`. `Invocations.Counting(counter)`, `CountingCandidates(counter)` and `Timing(duration)` return substitutions placing their wrappers. `algorithm.Iterations.Timing(duration)` times an algorithm's calls the same way. Read their accumulators through the run, as [Configurations](/guide/fundamentals/configurations#substituting-for-one-run) shows. `Counted` and `Timed` place the same wrappers directly around a selected configuration. The wrapper decides what is counted, so pass `OperatorCountMetric.Candidates` to `Counted` to count candidate work.

### Share accounting with a terminator

A count terminator holds the counter whose result it reads. Place a counting wrapper for that counter so successful calls update the same run-bound result:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-shared-accounting{csharp}

The run stops after two successful mutation invocations and `run.Result(mutations)` returns the measured accumulator. A terminator stops only its own stream, so place it on the root algorithm to stop the run. A counter placed nowhere stays at zero and never stops a positive-limit terminator. A limit of zero or less is already reached by a count or duration that is not negative, so `AfterOperatorCountTerminator` and `AfterOperatorDurationTerminator` stop at their first check unless something subtracted from the accumulator.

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

The receiver here is an `IOperator<Mutation, RealVector>`, which fixes the operation the wrapper names. One `Named<TOperation, TCandidate>` serves every operator role: creators, crossovers, evaluators, mutators, refiners, replacers, selectors, interceptors and terminators. Create it with `.Named(name)` or `Named.Create(child, name)`. Algorithms use `NamedAlgorithm.Create(child, name)` or `algorithm.Named(name)`. A consumer-defined configuration can implement `INamedConfiguration` directly.

Names compare exactly and case-sensitively. Several nodes may share a name, and all match. The wrapper and its child are separate configuration nodes: a name selects the wrapper, while a selection by role type can select both boundaries. Names do not change execution sharing or create caller paths. The child's concrete properties remain on the child configuration.

A name is useful when you cannot hold a reference to the target. Configurations built separately, for example by a factory method, contain equal but distinct nodes, so a reference selection matches only one of them. A name you assigned when building each configuration selects the same logical boundary in all of them.

## Cycles and turns

An algorithm observation's `Iteration` numbers the iterations of one call, as the algorithm sees them. A meta-algorithm that runs an inner algorithm again calls it again, so the inner iterations number from 1 again, whether its executor is fresh or reused. A clock over the iterations keeps counting across those calls.

A turn is one call of an inner algorithm. Its `Calls` source reports `Started`, then `Completed`, `Failed` or `Stopped`, including calls that yield no states. There is no separate cycle-start observation source: observe a cycle through the turns of its inner algorithms. The example counts calls of `exploitation` and combines both inner algorithms' call events:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-cycle{csharp}

`exploitation` runs two iterations per call. Its iteration trace holds (1, 1), (1, 2), (2, 1) and (2, 2) against its call counter. A `Started` observation reads that counter before its own call is counted. Yielded states and the call's end read the updated count. The combined event trace records both inner algorithms. Call observations provide no cycle number or slot index.

## Multi-objective ranking

Single-objective traces use the observed problem's objective comparer automatically. A multi-objective problem without a total order cannot supply a unique best, median, or worst. Ranking throws when first required, even for a singleton batch. There is no implicit lexicographic fallback.

Select an objective comparer explicitly when the trace needs a total order:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-lexicographic{csharp}

This makes dimension priority explicit and affects this trace's comparisons, including best-so-far accumulation. It does not change the problem or algorithm's objective. Analysis accepts the objective system's existing `IComparer<ObjectiveVector>` implementations. Outside analysis, `ObjectiveDirections.GetRequiredTotalOrder()` returns the objective's own total order. A missing total order is reported when an observation is ranked, because the problem is known only then.

To follow progress by dominance instead of imposing an order, measure the accumulated front. [Track progress toward the front](/examples/multi-objective#track-progress-toward-the-front) traces its hypervolume with the Experimental package.

## Experiments

An experiment runs the parameter candidates of its grids on each problem and repetition. Pass the same analyzers in the list of its `CreateRun` and read each trial's result through `trial.Run.Result(analyzer)`. [Experiments](/guide/execution/experiments#add-analysis) shows how placement works when parameter candidates vary.

## Observations and clocks of your own

An analyzer that combines several observation types, or a clock that reads something other than iterations, evaluations or elapsed time, is written against the same contracts the built-in ones use. [Observations and clocks](/extend/observations-and-clocks) shows both.

## Sources and `IObservable<T>`

A source resembles a cold `IObservable<T>`: it describes observations without producing any until something subscribes. Here, a trace from `Analyzer.Trace` or a callback from `Observing` subscribes when `Substitute` places it in the configuration. The library implements neither `IObservable<T>` nor Rx-style operators. A callback can feed observations into Rx, for example into a subject:

```csharp
var subject = new Subject<CrossoverObservation<RealVector>>();
var feed = crossover.Invocations.Observing(subject.OnNext);
var run = algorithm.CreateRun(problem, random, [feed]);
```

The callback runs on the thread that invoked the operator, inside the wrapped invocation. [Configurations](/guide/fundamentals/configurations#what-substitute-guarantees) covers what a callback means for persisting the configuration and who owns the state it captures.

## Next steps

- [Experiments](/guide/execution/experiments) continues the guide with parameter grids, repetitions and concurrency.
- [Analyzers and traces](/reference/analyzers) lists every source, analyzer, clock and retention.
- [Writing wrappers](/extend/writing-wrappers) shows complete typed and general wrapper examples and their placement.
