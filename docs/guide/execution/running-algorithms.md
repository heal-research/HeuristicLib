# Algorithm runs

Running an algorithm combines an immutable configuration with one problem and one explicit random source. Each execution starts with fresh run state.

## Choose how much control you need

Start with a completion method when you only need the final state. Choose streaming for progress or retain an explicit run when you need analysis, inspection or pause and resume. These entry points use the same algorithm configuration and execution machinery.

| What you need                   | Entry point                                                            | Continue below                                                                                 |
| ------------------------------- | ---------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| Final search state              | `algorithm.RunToCompletion(problem, random)` or `RunToCompletionAsync` | [Run to completion or stream](#run-to-completion-or-stream)                                    |
| Progress from a fresh execution | `algorithm.RunStreaming(problem, random)`                              | [Run to completion or stream](#run-to-completion-or-stream)                                    |
| Retain control of one execution | `algorithm.CreateRun(problem, random)`                                 | [Explicit runs](#explicit-runs-for-control-and-analysis)                                       |
| Analysis results                | Pass analyzers to `CreateRun`, then use `run.Result`                   | [Analysis](#explicit-runs-for-control-and-analysis) and [run results](#read-run-bound-results) |

Executor construction happens automatically. You do not need to manage those steps to use any of these entry points.

<ModelDiagram>

`RunStreaming` yields every search state of a fresh run. `RunToCompletionAsync` consumes the same stream and returns its last state.

</ModelDiagram>

## Run to completion or stream

Use `RunToCompletionAsync` when the final state is enough:

```csharp
var finalState = await algorithm.RunToCompletionAsync(
    problem,
    random,
    cancellationToken: cancellationToken);
```

Use `RunToCompletion` for synchronous completion. Both completion methods return the final search state without requiring you to retain a run object.

Use `RunStreaming` when the caller needs progress:

```csharp
await foreach (var state in algorithm.RunStreaming(problem, random, cancellationToken: cancellationToken))
{
    RenderProgress(state);
}
```

Each call on the configuration starts a new run. To continue an execution after ending enumeration early, retain an [explicit run](#pause-and-resume-an-explicit-run).

## Stopping budgets

Prefer an algorithm's own budget for normal configuration. A genetic algorithm exposes `MaximumGenerations`, which defaults to `GeneticAlgorithmDefaults.MaximumGenerations` (1000) rather than to no limit. Set it to `null` for a run that should end on a terminator alone. Other algorithms may use iterations, evaluations or a domain specific condition.

External wrappers are useful when an experiment must impose the same budget across algorithms that expose different controls. When comparing methods, evaluation count is often fairer than generation count because one generation can perform very different amounts of work.

## Stop, pause or cancel a run

There are three ways to end a run early. Only a paused run can continue.

|            | How                                                       | Current iteration | Run state   | Continue                                         |
| ---------- | --------------------------------------------------------- | ----------------- | ----------- | ------------------------------------------------ |
| **Stop**   | A terminator or a budget ends the search                  | Finishes          | `Completed` | No, the search is finished                       |
| **Pause**  | You call `RequestPause` or stop asking for the next state | Finishes          | `Paused`    | Yes, call `Stream` or `Complete` on the same run |
| **Cancel** | You cancel the token passed to `CreateRun`                | Is abandoned      | `Canceled`  | No, the run throws                               |

### Stop

A terminator decides after each state whether the search is finished. `CancellationTokenTerminator` lets a signal from outside decide, such as a stop button. The algorithm finishes its current iteration and the run returns its last state:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#stop-run{csharp}

Streaming a stopped run again returns an empty stream, and `Complete` returns its last state again. You can pass that state to another run, but that is essentially a new run of the algorithm:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#start-from-last-state{csharp}

The new run starts from the candidates of that state. It has its own random numbers and builds new executors, so generation limits, caches and adapted step sizes start again. If you may want to continue a search, pause it instead.

A cancellation token exists only in the running process and cannot be saved. Add the terminator right before the run, as above, to keep it out of a configuration you want to save.

### Pause

Call `RequestPause` on the run, for example from a pause button on another thread. The run finishes the iteration in progress and delivers its state: a stream ends after that state, and `Complete` returns it. `LifecycleState` tells a paused run from a finished one. Keep the run, and the next `Stream` or `Complete` continues exactly where the last one ended:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#pause-run{csharp}

A run computes a state only when you ask for it, so leaving the loop over its stream pauses the run too. The run checks a pause request between states, so a pause cannot end an iteration that never finishes. Cancel the run for that. A request while no stream is active has no effect.

`RunToCompletion` and `RunStreaming` create a run you never see, so they offer no pause. Create the run yourself to pause it.

### Cancel

Cancel the token passed to `CreateRun`, for example when the application shuts down or one evaluation hangs. `RunToCompletion` and `RunStreaming` pass their token to the run they create. Operators and problems receive this token and can end in the middle of their work. The run then throws an `OperationCanceledException` that carries your token:

- When you **stream**, the states you already received stay valid. Asking for the next one throws.
- When you **run to completion**, the call throws and returns no state, so an unfinished result is never mistaken for a finished one.

Stream the states if you want to keep the last one:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#cancel-run{csharp}

Cancellation can leave executors in any state, so the run refuses to continue. Its analysis results stay readable.

Cancellation is cooperative, as everywhere in .NET. Batches check the token between candidates. A single evaluation that ignores the token runs to its end, see [Slow evaluations](/guide/fundamentals/problems#slow-evaluations).

A token with a timeout cancels too. Use a [budget](#stopping-budgets) to limit a run and still get its result.

### Several requests at once

A pause button and an application shutdown can act during the same iteration. Before the run starts its next iteration, it checks the requests in this order, and the first one that applies decides. So the way a stream ends always matches `LifecycleState`:

| Order | Request                                             | The stream             | Run state   |
| ----- | --------------------------------------------------- | ---------------------- | ----------- |
| 1     | The token passed to `CreateRun` was canceled        | Throws with that token | `Canceled`  |
| 2     | The token passed to `WithCancellation` was canceled | Throws with that token | `Paused`    |
| 3     | `RequestPause` was called                           | Ends                   | `Paused`    |
| 4     | None of these, and the algorithm has no next state  | Ends                   | `Completed` |

A request never takes back a state. An iteration that finishes before it notices a cancellation delivers its state to the stream, and the cancellation takes effect before the next iteration. `Complete` throws then.

The algorithm reports that it has no next state only when the run asks for one, after all requests are checked. A pause during the last iteration therefore leaves the run `Paused` at its last state. Continuing it computes nothing more and completes the run, and `Complete` returns that last state again.

## Reproducibility

Create the random number generator from a recorded seed:

```csharp
var random = RandomNumberGenerator.Create(seed: 123);
```

The algorithm forks that source deterministically for its work. [Randomness](/guide/execution/randomness) shows how to draw values, fork independent streams and reproduce reported results.

## Run batches in parallel

Problems that evaluate one candidate at a time, such as `SymbolicRegressionProblem` and other problems derived from `SingleSolutionProblem`, have a `MaxDegreeOfParallelism` property. So do operators that process a batch item by item, such as the single-candidate creators, crossovers, mutators, refiners and evaluators. The property means what `ParallelOptions.MaxDegreeOfParallelism` means in .NET. The default, 1, processes the items in order on the calling thread, without any scheduling cost. A larger value caps how many items run at once, and -1 runs up to one item per processor core. Each item forks its random number generator from its batch position, so the setting changes how long a batch takes but not its result.

Run in parallel where the run time goes, which is usually evaluation and refinement:

- When evaluating a candidate takes long, as for a simulation or a symbolic regression problem with many training rows, set `MaxDegreeOfParallelism` on the problem. The ordinary evaluator passes the whole batch to it.
- When refinement dominates, as [numeric parameter fitting](/guide/domains/symbolic-regression#numeric-parameter-fitting) often does, set it on the refiner.

Leave cheap operators at 1. Most creators, crossovers and mutators take so little time per item that handing items to other threads gains little and, for small batches, costs time.

A parallel batch hands out one item at a time to whichever worker is free. Items of uneven cost, such as expression trees of different sizes, therefore spread across the workers, and a slow item holds up no other item.

An [experiment](/guide/execution/experiments#control-concurrency) can also run its trials in parallel. Trials and batch items share the same processor cores, so usually run only one of the two in parallel and leave the other at 1. Parallel trials never wait for each other, while a parallel batch waits for its slowest item before the algorithm continues. Prefer parallel trials when an experiment has at least as many trials as cores. Run batches in parallel when a single run must finish sooner, such as one long run or an experiment with fewer trials than cores.

## Explicit runs for control and analysis

Create a run object when you need to retain execution control, attach analyzers or inspect results owned by one execution:

```csharp
var run = algorithm.CreateRun(problem, random);
var finalState = await run.CompleteAsync();
```

Completing an explicit run follows the same path as `algorithm.RunToCompletionAsync(problem, random)`. Each `CreateRun` creates independent executors and run results ([Introduction](/guide/#configurations-and-executors)). The explicit form gives access to the run lifecycle and `run.Result(configuration)`.

Pass analysis to `algorithm.CreateRun(problem, random, [analyzer])`. [Configurations](/guide/fundamentals/configurations#substituting-for-one-run) explains how substitutions for one run differ from a configuration you keep with `Substitute`, and which configuration names their targets when a budget produced the algorithm. [Analysis of algorithm runs](/guide/execution/observability-and-analysis) shows the analyzers you can pass.

## Read run-bound results

An analyzer creates one result per run. Pass it to `algorithm.CreateRun(problem, random, [analyzer])`, then read it with `run.Result(analyzer)`. An analyzer that places wrappers must be held by the run's algorithm, or lookup throws unless a declared delegate prevents proving it absent. A lookup before execution creates the result lazily. Execution and later reads use the same object. Reusing an analyzer across runs gives each run independent data, and one run keeps one result for all placements of an analyzer, also across child activations such as the turns of a cycle. Counters and durations also create run results, read through their configurations in the same way.

A result stays readable after completion, cancellation, failure and pausing. Whether a read during execution is safe depends on the result type: a trace supports snapshots, while an accumulating result is read once execution has stopped.

Private execution data, such as a cache, belongs to an executor, not to the run. [How execution works](/extend/how-execution-works) explains the difference.

## Pause and resume an explicit run

An explicit `AlgorithmRun` is returned in `Ready` without constructing the executor graph. Its `LifecycleState` is `Ready`, `Running`, `Paused`, `Completed`, `Canceled` or `Failed`. The run accepts no further analyzers after `CreateRun` returns. The first call to `Stream` builds the executors, so setup errors are thrown there. A stream reserves the run when you first read it, and a stream you never read leaves the run as it was. Consume each returned stream only once. Requesting or reading another stream while one is being read throws without changing the active execution.

A pause request or ending enumeration early, including disposing the stream, leaves the run `Paused`. Call `Stream` or `Complete` again on the same run to resume its retained iterator, executors and run-bound results. The root algorithm is resolved only on the first start. Resuming continues the retained iterator. Supply an initial state only on that first start. `Stream` and `Complete` take no token. A token passed to `WithCancellation` ends that loop with an `OperationCanceledException` before the next iteration starts and leaves the run `Paused`. Only the token passed to `CreateRun` reaches the operators. If it is canceled before you leave the loop, the run is `Canceled` and not `Paused`, see [Several requests at once](#several-requests-at-once).

<RunLifecycle>

`AlgorithmRun` states. Each returned stream has one consumer. A failed or canceled run cannot resume.

</RunLifecycle>

Natural completion sets `Completed` after iterator cleanup succeeds. If the executor throws while it is built, during iteration or during that cleanup, the run disposes the iterator and propagates the exception. It sets `Canceled` for an `OperationCanceledException` after the run's token was canceled and `Failed` otherwise. A timeout inside an evaluation is therefore a failure. A failed or canceled run cannot resume. A construction failure also ends its resolution scope tree.

A canceled run stays `Canceled` even if cleaning up its iterator throws. [Experiment runs](/guide/execution/experiments#pause-or-cancel-an-experiment) pause, resume and cancel the same way.

## Next steps

- [Search states](/guide/execution/search-states) continues the guide with what a run yields.
