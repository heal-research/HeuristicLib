# Algorithm runs

Use the same algorithm configuration to get one answer, stream every generation or retain a run for analysis. Each fresh execution takes a problem and a random source.

## Choose how much control you need

Start with a completion method when you only need the final state. Choose streaming for progress or retain an explicit run when you need analysis, inspection or pause and resume. These entry points use the same algorithm configuration and execution machinery.

| What you need                   | Entry point                                                            | Continue below                                                                                 |
| ------------------------------- | ---------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| Final search state              | `algorithm.RunToCompletion(problem, random)` or `RunToCompletionAsync` | [Run to completion or stream](#run-to-completion-or-stream)                                    |
| Progress from a fresh execution | `algorithm.RunStreaming(problem, random)`                              | [Run to completion or stream](#run-to-completion-or-stream)                                    |
| Retain control of one execution | `algorithm.CreateRun(problem, random)`                                 | [Explicit runs](#explicit-runs-for-control-and-analysis)                                       |
| A run in the background         | `RunSession.Create(token => algorithm.CreateRun(...))`                 | [Background runs](#keep-a-run-going-in-the-background)                                         |
| Analysis results                | Pass analyzers to `CreateRun`, then use `run.Result`                   | [Analysis](#explicit-runs-for-control-and-analysis) and [run results](#read-run-bound-results) |

Executor construction happens automatically. You do not need to manage those steps to use any of these entry points.

<ModelDiagram>

`RunStreaming` yields every search state of a fresh run. `RunToCompletionAsync` consumes the same stream and returns its last state.

</ModelDiagram>

## Run to completion or stream

Use `RunToCompletionAsync` when the final state is enough:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#run-to-completion{csharp}

Use `RunToCompletion` for synchronous completion. Both completion methods return the final search state without requiring you to retain a run object.

Use `RunStreaming` when the caller needs progress:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#run-streaming{csharp}

Each call on the configuration starts a new run. To continue an execution after ending enumeration early, retain an [explicit run](#pause-and-resume-an-explicit-run).

### Keep the calling thread free

The calling thread does the work, also with `RunToCompletionAsync` and `RunStreaming`. Runs started one after another therefore do not overlap, and a run started on a user interface thread freezes the window. Move the run to the thread pool with `Task.Run`. For a stream, move the whole loop, because the thread that asks for a state computes it:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#run-in-background{csharp}

`Progress<T>` calls back on the user interface thread that created it. [Experiments](./experiments#control-concurrency) run their trials on the thread pool for you.

Do not call the blocking `RunToCompletion` or `Complete` on a user interface thread, and do not read an algorithm's stream there with a synchronous `foreach`. An algorithm of your own that awaits something, such as a request to a simulation server, would wait forever for the thread you block.

## Stopping budgets

Population algorithms stop after `MaximumGenerations` at the latest, 1000 by default. `CMAEvolutionStrategy` can stop earlier and gives its reason in `StopReason`. `OffspringSelectionGeneticAlgorithm` also stops when a generation reaches `MaximumSelectionPressure`. `ParticleSwarmOptimization` stops after `MaximumIterations`, also 1000 by default. `HillClimber` has no generation limit and ends when a step finds no improvement. `RandomSearch` stops after `MaximumCandidates` candidates, 100,000 by default.

To stop on something else, wrap the algorithm. `GeneticAlgorithm` and `OffspringSelectionGeneticAlgorithm` also accept a `Terminator` of their own. Set `MaximumGenerations` to `null` to remove the generation limit. The other criteria of the algorithm still apply:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#stopping-budgets{csharp}

The limits are extension methods of the algorithm in `HEAL.HeuristicLib`. The [operator reference](/reference/operators#terminators) lists all terminators.

| Limit                               | How it ends the run                                 |
| ----------------------------------- | --------------------------------------------------- |
| `LimitedToCandidates`               | After this many candidates in the operator you pass |
| `LimitedToDuration`                 | After the algorithm has worked for this long        |
| `TerminatedBy(TargetTerminator...)` | Once a candidate reaches the target value           |
| `TerminatedAfterIterations`         | After this many states                              |

Each limit is checked after a state is yielded. The iteration in progress finishes first, so a run can exceed its budget by up to one whole iteration. That can be a lot. One iteration of offspring selection may evaluate many times the population size, and slow evaluations can overshoot a time limit by far. With `MaximumSelectionPressure` set to `null`, an iteration of offspring selection may never end, and then no budget stops it. The time you spend on a streamed state does not count toward the duration.

Use an evaluation budget to [compare algorithms](/examples/compare-algorithms#give-every-algorithm-the-same-budget), because one generation can cost very different amounts of work. [Budgets on operator work](/guide/fundamentals/operator-composition#budgets-on-operator-work) shows how to limit the work of other operators.

## Stop, pause or cancel a run

There are three ways to end a run early. Only a paused run can continue.

| Action     | How                                                       | Current iteration | Run state   | Continue                                         |
| ---------- | --------------------------------------------------------- | ----------------- | ----------- | ------------------------------------------------ |
| **Stop**   | A terminator or a budget ends the search                  | Finishes          | `Completed` | No, the search is finished                       |
| **Pause**  | You call `RequestPause` or stop asking for the next state | Finishes          | `Paused`    | Yes, call `Stream` or `Complete` on the same run |
| **Cancel** | You cancel the token passed to `CreateRun`                | Is abandoned      | `Canceled`  | No, the run throws                               |

<RunLifecycle>

Follow one explicit algorithm run. Both a paused run and a canceled run retain their results. Only the paused run can continue.

</RunLifecycle>

### Stop

A terminator decides after each state whether the search is finished. `CancellationTokenTerminator` lets a signal from outside decide, such as a stop button. The algorithm finishes its current iteration and the run returns its last state:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#stop-run{csharp}

Streaming a stopped run again returns an empty stream, and `Complete` returns its last state again. You can pass that state to another run, but that is essentially a new run of the algorithm:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#start-from-last-state{csharp}

The new run gets fresh executors and its own random source. What carries over depends on the state. A genetic algorithm starts with the supplied population. [CMA-ES](/guide/fundamentals/algorithms#cma-es) also retains its learned distribution, and a [particle swarm](/guide/algorithms/particle-swarm) its velocities and remembered positions. If you may want to continue a search, pause it instead.

A cancellation token exists only in the running process and cannot be saved. Add the terminator right before the run, as above, to keep it out of a configuration you want to save.

### Pause

`RequestPause()` finishes the current iteration and delivers its state. The stream then ends or `Complete` returns. Check `LifecycleState` and resume on the same run.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#pause-run{csharp}

Leaving a stream pauses it too. Pause requests outside active consumption have no effect. To interrupt a stuck iteration, cancel the run.

`RunToCompletion` and `RunStreaming` create a run you never see, so they offer no pause. Create the run yourself to pause it.

### Cancel

Cancel the `CreateRun` token to interrupt operators and problems. `RunToCompletion` and `RunStreaming` forward their token. The run throws `OperationCanceledException` with that token.

- When you **stream**, the states you already received stay valid. Asking for the next one throws.
- When you **run to completion**, the call throws and returns no state, so an unfinished result is never mistaken for a finished one.

To keep the last state, create the run yourself and read `run.LastState`:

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

A pause during the final iteration leaves the run `Paused`. Resuming discovers the end and returns the last state without more work.

## Reproducibility

Create the random number generator from a recorded seed:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-seeded-run{csharp}

The algorithm forks that source deterministically for its work. [Randomness](/guide/execution/randomness) shows how to draw values, fork independent streams and reproduce reported results.

## Run batches in parallel

`SingleSolutionProblem` and operators processing individual batch items expose `MaxDegreeOfParallelism`. The default `1` runs sequentially on the calling thread. Larger values cap concurrent items. `-1` allows one per core. Random forks depend on batch position, so scheduling preserves the assigned streams.

Run in parallel where the run time goes, which is usually evaluation and refinement:

- When evaluating a candidate takes long, as for a simulation or a symbolic regression problem with many training rows, set `MaxDegreeOfParallelism` on the problem. The ordinary evaluator passes the whole batch to it.
- When refinement dominates, as [numeric parameter fitting](/guide/domains/symbolic-regression#numeric-parameter-fitting) often does, set it on the refiner.

Leave cheap operators at 1. Most creators, crossovers and mutators take so little time per item that handing items to other threads gains little and, for small batches, costs time.

A parallel batch hands out one item at a time to whichever worker is free. Items of uneven cost, such as expression trees of different sizes, therefore spread across the workers, and a slow item holds up no other item.

Prefer [parallel trials](./experiments#control-concurrency) when you have at least one per core. Otherwise parallelize batch items to shorten one run. Each batch waits for its slowest item. Leave the other level at `1` to avoid contention.

## Explicit runs for control and analysis

Create a run object when you need to retain execution control, attach analyzers or inspect results owned by one execution:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#explicit-run{csharp}

Attach [analyzers](./observability-and-analysis) with `algorithm.CreateRun(problem, random, [analyzer])`. These [substitutions](../fundamentals/configurations#substituting-for-one-run) affect only this run.

## Read run-bound results

Keep the analyzer instance you passed to `CreateRun`. Use that same instance to retrieve the result.

| When you read                                      | What to expect                                                                                                                                                                                |
| -------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Before the first stream                            | `run.Result(analyzer)` creates an empty result on demand.                                                                                                                                     |
| During execution                                   | A [trace snapshot](/guide/execution/observability-and-analysis#read-a-trace-while-a-run-is-active) gives you a stable copy. Wait for execution to stop before reading an accumulating result. |
| After a pause, completion, cancellation or failure | You can still read the data the run collected.                                                                                                                                                |

All placements of one analyzer share a result across cycle turns. Other runs have separate results. Private caches stay with the [executor](/extend/how-execution-works).

::: details Why did result lookup throw?
Verify the analyzer instance and configuration. Lookup throws for a provably missing analyzer. A declared delegate can prevent this check.
:::

## Pause and resume an explicit run

`CreateRun` fixes analyzers in `Ready`. `Stream()` builds executors. The first read reserves the run for a single consumer. A competing stream throws without disturbing it.

Call `RequestPause()` or leave the loop to pause. Resume with `Stream()` or `CompleteAsync()` on the same run. Only the first start accepts an initial state.

### Pause after two states

In the [pause and resume recipe](/examples/cookbook#pause-and-resume), leaving the loop after two samples pauses execution. `CompleteAsync()` continues the same iterator, executors and trace. A new `CreateRun` would start over.

### Distinguish cancellation from failure

| Where you supply the token                           | What cancellation does                                                     | Can you resume?        |
| ---------------------------------------------------- | -------------------------------------------------------------------------- | ---------------------- |
| `run.Stream().WithCancellation(token)`               | Ends this loop with `OperationCanceledException` before the next iteration | Yes, the run pauses    |
| `algorithm.CreateRun(..., cancellationToken: token)` | Reaches the operators and cancels the run                                  | No, create another run |

`Stream` and `CompleteAsync` take no token. If both tokens are canceled, [run cancellation takes priority](#several-requests-at-once).

Successful cleanup sets `Completed`. Exceptions propagate after disposal. `OperationCanceledException` sets `Canceled` only when the run token was canceled. Other errors, including evaluation timeouts, set `Failed`. Neither state can resume. Construction failure also closes the resolution scope tree.

`run.Failure` keeps the exception of a `Failed` run. `run.LastState` keeps the last state the run yielded, or null if there was none. Both can be read from any thread, so a caller that did not read the stream learns how the run ended.

The run is still `Running` while it cleans up. Once `LifecycleState` is `Completed`, `Canceled` or `Failed`, its results no longer change, so another thread that waits for the end can read them. A canceled run ends as `Canceled` even if cleaning up its iterator throws. [Experiment runs](/guide/execution/experiments#pause-or-cancel-an-experiment) pause, resume and cancel the same way.

## Keep a run going in the background

A run computes only while someone reads its stream. A `RunSession` reads it on the thread pool, so the run continues while callers come and go, such as the requests of a web server or a window that the user closes and opens again.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunSessionDocumentationSpecs.cs#run-session{csharp}

Pass the token to `CreateRun`, because `session.Cancel()` cancels it. Without it, `Cancel()` cannot interrupt an iteration, and the run stays paused without cleaning up. `Create` also takes an initial state.

`Follow` yields the current status at once, then the newest one after each new search state or status change, and ends with the final status. The state you read from `session.Run` is at least as new. An observer that is slower than the run misses the states in between and never holds the run up. Attach an [analyzer](./observability-and-analysis) when you need all of them.

To wait for the end, take the last status. This also works when the run has already ended:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunSessionDocumentationSpecs.cs#run-session-end{csharp}

A failure is stored in the status and never thrown at an observer.

### Control a run from several callers

Any thread can call these methods at any time. They return `false` when the request comes too late.

| Request          | Ready              | Running                          | Pausing                | Paused             | Canceling | Ended   |
| ---------------- | ------------------ | -------------------------------- | ---------------------- | ------------------ | --------- | ------- |
| `Start()`        | Starts             | No effect                        | Withdraws the pause    | Continues          | `false`   | `false` |
| `RequestPause()` | No effect          | Pauses after the iteration       | No effect              | No effect          | `false`   | `false` |
| `Cancel()`       | Ends as `Canceled` | Aborts, also within an iteration | Aborts in the same way | Ends as `Canceled` | No effect | `false` |

A canceled run can still end as `Completed` when it was about to, or as `Failed` when it throws another exception or cannot be built.

`status.PauseRequested` is true until the pause takes effect. `status.CancelRequested` stays true after the end. Once `status.HasEnded` is true, the run no longer executes, and its last state and results stay as they are.

- **Control the run only through the session.** Reading the stream of `session.Run` takes the run away from the session. The session can then end as `Failed` while the run goes on, and can no longer cancel it.
- **Cancel a paused run that you no longer need.** Its algorithm cleans up only then.
- **An operator that ignores the token keeps the run `Running`** until it returns, as without a session.

A session has no name, queue or time limit and saves nothing. Your application decides when to start a run and how long to keep it. [Experiments](./experiments#run-an-experiment-in-the-background) can have a session too.

## Next steps

- [Search states](/guide/execution/search-states) continues the guide with what a run yields.
