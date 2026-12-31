# External evaluation

Let something other than a C# method score your candidates, such as a native library, a simulation program or a remote service. The algorithm, its operators and the run stay the same. Only the problem changes.

| What scores the candidates                     | Use                                                                                                                       |
| ---------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| A function that takes many candidates at once  | [`FuncProblem`](#score-a-batch-in-one-call) with a function of a list                                                     |
| A service or program that answers later        | [`ConcurrentTasks.Execute`](#send-requests-to-a-service) in a problem of your own                                         |
| A method that computes or blocks per candidate | A `FuncProblem` or `SingleSolutionProblem`, as [Slow evaluations](/guide/fundamentals/problems#slow-evaluations) explains |

The examples use these namespaces:

<<< ../../../test/HeuristicLib.Tests.Docs/Interop/ExternalEvaluationDocumentationSpecs.cs#external-evaluation-imports{csharp}

## Score a batch in one call

Some code is fastest when it gets many candidates at once, such as a matrix library or a model on a graphics card. Here `ScoreAll` stands for your own function:

<<< ../../../test/HeuristicLib.Tests.Docs/Interop/ExternalEvaluationDocumentationSpecs.cs#batch-function{csharp}

The function returns one objective vector for each candidate, in the same order. A list of another size, or a vector with the wrong number of objectives, ends the run with an error. `FuncProblem` does not split the batch or run it in parallel, so that is up to your function.

The function can also take an `IRandomNumberGenerator` and, after it, a `CancellationToken`. Take all random numbers from the generator, so that a run can be repeated from its seed. A function that runs long checks the token, because nothing else can interrupt it.

The size of a batch varies. It is often smaller than the population, for example when elites keep their values or a cache already knows some candidates. Parallel trials of an experiment call the function from several threads at once. If your library or device cannot do that, put a lock around the call.

## Send requests to a service

`ConcurrentTasks.Execute` sends one request per candidate, waits for the answers and returns them in candidate order, whichever comes first. The problem passes its batch on:

<<< ../../../test/HeuristicLib.Tests.Docs/Interop/ExternalEvaluationDocumentationSpecs.cs#service-problem{csharp}

`ISimulationClient` stands for your connection, for example over HTTP or to a worker process. It must allow calls from several threads at once. Create the problem with the number of requests that the service takes at once:

<<< ../../../test/HeuristicLib.Tests.Docs/Interop/ExternalEvaluationDocumentationSpecs.cs#service-run{csharp}

**The limit** belongs to the `SemaphoreSlim`. Everything that shares the semaphore shares the limit, such as parallel trials of an experiment on one problem, or two problems that use one service. Their batches take turns. Do not dispose the semaphore while a run uses it.

**Randomness** comes from the seed that each request sends. Every candidate has a random source of its own. If the service gives the same answer for the same candidate and seed, the search does not depend on the limit or on the order of the answers.

**Saved configurations** do not contain the client. It belongs to the problem, and the program supplies the problem when it creates a run.

## How a batch ends

| What happens                     | The other requests                      | The run                                                    |
| -------------------------------- | --------------------------------------- | ---------------------------------------------------------- |
| Every request is answered        |                                         | Continues                                                  |
| A request throws                 | Are canceled, and no further one starts | Throws the original exception and ends as `Failed`         |
| The token of the run is canceled | Are canceled, and no further one starts | Throws `OperationCanceledException` and ends as `Canceled` |

In every case, the batch waits until all requests it started have ended. A canceled batch whose requests all succeed anyway returns their answers. Pass the token on to your client, because a request that ignores it holds up the end of the run. A [pause](/guide/execution/running-algorithms#pause) cancels nothing and also waits for the running batch, which can take long with slow simulations.

The batch throws the original exception, but an experiment and a `RepeatingEvaluator` with parallel repeats wrap it in another one.

A candidate that the service cannot simulate does not have to end the run. Give it the worst objective value instead. `SimulationFailedException` stands for the error that your client reports for such a candidate:

<<< ../../../test/HeuristicLib.Tests.Docs/Interop/ExternalEvaluationDocumentationSpecs.cs#failed-candidate{csharp}

Catch only this error, and only while the token is not canceled. A canceled request can end with any error, and its candidate would get a value that nobody computed.

## Repeat lost requests

HeuristicLib does not repeat requests or limit their time, because only you know which errors are temporary. This problem does both:

<<< ../../../test/HeuristicLib.Tests.Docs/Interop/ExternalEvaluationDocumentationSpecs.cs#patient-problem{csharp}

Adapt the exception types and the times to your client, and keep these rules:

- **Draw the seed once**, before the first attempt. Every attempt then asks for the same simulation, and a lost answer does not change the search.
- **Pause before you repeat**, also after a time limit, because some clients report a lost connection that way. Without a pause, all attempts are used up while a service restarts. The waiting request keeps its slot, so a service in trouble gets fewer requests.
- **Tell a time limit from a cancellation.** Both arrive as `OperationCanceledException`. Only the token passed to `SimulateAsync` says whether the batch was canceled.

Do not wrap the evaluator in a `RetryOperator` for this. It repeats the whole batch with new random numbers. Counters and evaluation budgets count candidates, not requests.

## Run many searches at once

A run blocks one thread while it waits for its batch. That costs little up to about two waiting runs per processor. Beyond that, the thread pool has no thread left to receive the answers. Runs become slow, and requests can exceed their time limit although the service answered in time. Raise the minimum of the pool once at startup, by one thread per parallel trial:

```csharp
ThreadPool.GetMinThreads(out var workers, out var completionPorts);
ThreadPool.SetMinThreads(workers + parallelTrials, completionPorts);
```

The setting applies to the whole process. [Experiments](/guide/execution/experiments#control-concurrency) run one trial at a time by default and one per processor with `-1`, and neither needs it.

## Next steps

- [Compare runs](/guide/execution/experiments) repeats a search and runs trials in parallel.
- [Randomness](/guide/execution/randomness) explains how to draw values and reproduce results.
