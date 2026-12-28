# Observations and clocks

Count how many offspring a mutator produces in each iteration. You need two observations to answer that question. A mutation call tells you how many offspring to add, and a yielded state tells you when to close the count.

<script setup>
import AnalyzerPlacement from "../.vitepress/theme/figures/AnalyzerPlacement.vue";
</script>

## An analyzer over several observation types

<AnalyzerPlacement>

Compare the original graph with the graph after substitution. Solid branches show the selected children. The two orange arrows show where the wrappers report during execution. Both recorders update the same result.

</AnalyzerPlacement>

An analyzer that combines different observation types derives from `Analyzer<TResult>` and implements `IObservationReceiver<TObservation>` once for each type. These types and the observation records are in `HEAL.HeuristicLib.Analysis`. The analyzer needs three parts:

- `CreateSubstitutions` places one observation wrapper per boundary with `source.RecordingInto(this)`.
- `CreateExecutionNode` creates an empty result for each run. The result implements `IRunResult`, from `HEAL.HeuristicLib.Execution`, and synchronizes its own updates.
- Each `CreateRecorder` looks up the run's result with `results.Result(this)` and returns the callback for its observation type.

This analyzer counts the candidates the mutator produces in each yielded iteration. Mutation observations add to a pending count, and each iteration observation closes it:

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-mixed-analyzer{csharp}

Attach it like any other analyzer and read its result after the run:

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-mixed-analyzer-usage{csharp}

The first iteration is the initial population, which the mutator has not touched, so its count is zero. `run.Result` looks a result up by the analyzer reference, so the analyzer is a class and keeps no collected data itself. The data lives in the result, which keeps independent runs, including concurrent ones, apart. [Analyzer architecture](/contributing/architecture/analyzers#accumulating-analyzers) describes the library's own analyzers of this kind, such as the Experimental genealogy analyzer.

For built-in alternatives, see [analysis tools](/guide/execution/observability-and-analysis). For a new operation, see [Make the operation observable](/extend/defining-operations#make-the-operation-observable).

## Publish the result

To let programs outside the application [follow your result](/guide/execution/published-results), implement `IRowSource<TRow>` on it. `Read` returns what a reader has to change since its cursor. For a list that only grows, the reader keeps its rows and receives the others:

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-row-source{csharp}

Name the table and its columns with `ResultProjection.Create`:

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-row-source-usage{csharp}

Three rules keep every reader correct:

- **Read the rows and the version under the lock that recording holds.** Otherwise a reader can receive half of an update.
- **Count each change that a reader could miss in the version.** Appending a row needs no count, because the number of rows shows it. Replacing or removing a row does. When the version of the cursor differs, keep only the rows that cannot have changed since, or none.
- **Return rows that never change.** They are used after the lock is released.

A reader can have fewer rows than the state of its version had, so never assume that a cursor names a complete state. Keep nothing for a cursor that has more rows than there are or a newer version than the present one.

## Save an analyzer with the algorithm

An analyzer that is placed in an algorithm can be [saved with it](/guide/configuration/persistence#save-an-analysis-with-the-search) like any other configuration. Give it a `[Configuration]` identifier, one public constructor for the catalog and parameter declarations, as [Authoring discoverable configurations](/extend/configuration) describes.

- **Declare what creates the result**, such as clocks, counters, a retention policy and settings. They then appear as children of the analyzer, so substitutions and documents reach them.
- **Do not declare what the analyzer observes.** After placement, the wrapper around the observed operator or algorithm holds the analyzer. A declared source would hold the original operator a second time, and a later substitution would copy the analyzer to replace the operator in it. The copy is not the instance that you read the result with. If the analyzer keeps a source in a field, suppress `HLib0004` there and give that reason.
- **Name the observation if it is your own.** Mark an observation record with `[ConfigurationOption]`, so that a document can select it for the `Observation` of an `ObservedOperator` or `ObservedAlgorithm`.

A retention policy of your own is a record that derives from `TraceRetention`. Give it an identifier and override `GetParameters` with its settings to save it too.

## An algorithm boundary of your own

An algorithm offers its yielded states as `Iterations` and the start and end of each call as `Calls`. To observe another boundary, such as the final state of each call, declare an observation record that implements `IAlgorithmObservation<TCandidate, TSearchState, TSelf>`. Its static `Wrap` wraps the algorithm's executor, for example in a `WrappingAlgorithmExecutor<TSearchState>`, and passes what it observes to `record`. Create the source with `ObservationSource.Create<TCandidate, TSearchState, TObservation>(algorithm)`, as the built-in boundaries do. The source traces, counts and records into an analyzer like theirs, and `new ObservedAlgorithm<TCandidate, TSearchState, TObservation>(algorithm, receiver)` places its wrapper explicitly.

## A clock of your own

A custom clock implements `IClock<TTime>`. Its typed `CreateExecutionNode(ResolutionScope)` creates a reading for the run. The boxed construction delegates to it. The root owns one reading per clock instance and run. Its `Read()` may be called concurrently and must preserve the observed computation.

Typed reads such as `At(clock)` and `By(clock)` infer `TTime` through `IClock<TTime>`. Mixed clock lists use `IReadOnlyList<IClock>`, and `results.Result(clock)` infers its type through `IClock`. Through `IClock<TTime>` it needs an explicit result type because the typed interface has two configuration-node constructions.

A clock only reads. If it also needs wrappers to update its value, it implements `ISubstitution`, and the caller lists it after the analyzers that read it. A clock that observes calls holds a private `Counter`: its recorder increments the run's accumulator, and its reading reads that same root accumulator. It places an observation wrapper for itself through a `SubstitutionGroup`. Traces and best-so-far analyzers place no clocks. `Clock.Elapsed` needs no placement.

## Next steps

- [Analyzer architecture](/contributing/architecture/analyzers) for how analyzers, recorders and run results fit together.
- [Write wrappers](/extend/writing-wrappers) for wrappers that act on calls rather than observe them.
