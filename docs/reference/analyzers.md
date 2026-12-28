# Analyzers and traces

The analysis building blocks of the core package. [Analysis of algorithm runs](/guide/execution/observability-and-analysis) shows how to place them and read their results.

<PageLookup label="Find a source, analyzer or clock" example="Try retention or elapsed" />

## Observation sources

A source names a boundary to observe. Creating one installs nothing.

| Source                 | Observes                                            | Observation                                              |
| ---------------------- | --------------------------------------------------- | -------------------------------------------------------- |
| `operator.Invocations` | Each successful call of the operator                | The operation's record, such as `MutationObservation<T>` |
| `algorithm.Iterations` | Each state the algorithm yields, after interceptors | `AlgorithmObservation<T, TState>`                        |
| `algorithm.Calls`      | The start and outcome of each executor call         | `AlgorithmCallObservation<T, TState>`                    |

Every operation offers `Invocations`, including operations you [define](/extend/defining-operations).

## Analyzers

Pass an analyzer to `CreateRun` and read its result with `run.Result(analyzer)`.

| Analyzer                                                                            | Records                                                            | Result                           |
| ----------------------------------------------------------------------------------- | ------------------------------------------------------------------ | -------------------------------- |
| `Analyzer.BestSoFar<T>()`                                                           | The running best candidate at the innermost evaluators             | `BestSoFarCurve<T>`              |
| `Analyzer.BestSoFar(evaluator)`                                                     | The running best candidate at one evaluator                        | `BestSoFarCurve<T>`              |
| `algorithm.Iterations.TracePopulationQuality()`                                     | Best, median and worst objective vector of each yielded population | `Trace<BestMedianWorst>`         |
| `algorithm.Iterations.TracePopulationCandidates()`                                  | Best, median and worst candidate of each yielded population        | `Trace<BestMedianWorstEntry<T>>` |
| `source.Trace(value)` or `Analyzer.Trace(sources, value)`                           | One value per observation                                          | `Trace<TValue>`                  |
| `source.Aggregate(create, update)` or `Analyzer.Aggregate(sources, create, update)` | One state updated by every observation                             | The state you create             |

Each trace and best-so-far analyzer takes optional `clocks` and `retention` arguments. A best-so-far curve point carries its `Evaluations`, `Value` and `Candidate`. A trace offers `SampleCount`, `Latest`, `Snapshot()` and `By(clock)`.

### Published tables

These methods publish the result of an analyzer as a table for other programs. List the tables in a `ResultProjections` and [open them for each run](/guide/execution/published-results).

| Method                                                   | Rows of the table                                                                         |
| -------------------------------------------------------- | ----------------------------------------------------------------------------------------- |
| `best.ToTable(name)` or `best.ToTable(name, columns)`    | The retained points of a best-so-far analyzer                                             |
| `best.ToLatest(name, row, columns)`                      | One row computed from the latest point                                                    |
| `trace.ToTable(name, columns)`                           | The retained entries of a trace                                                           |
| `aggregate.ToTable(name, rows, columns)`                 | The rows you read from the state, all again after an update                               |
| `ResultProjection.Create(name, analyzer, rows, columns)` | The rows of an [analyzer of your own](/extend/observations-and-clocks#publish-the-result) |

## Clocks

A clock gives each recorded entry its time. Pass clocks in the `clocks` argument of a trace.

| Clock            | Reads                                           |
| ---------------- | ----------------------------------------------- |
| `counter.Clock`  | The count of a `Counter`                        |
| `duration.Clock` | The time of a `Duration`                        |
| `Clock.Elapsed`  | The time the run spends advancing its algorithm |

## Counting and timing

Counters and durations record nothing until a placement updates them. Pass the placement to `CreateRun` or `Substitute`, after the analyzers that read it.

| Placement                            | Updates                                                                                                          |
| ------------------------------------ | ---------------------------------------------------------------------------------------------------------------- |
| `source.Counting(counter)`           | Counts an operator's successful calls, the states of `algorithm.Iterations` or the started `algorithm.Calls`     |
| `source.CountingCandidates(counter)` | Counts the candidates of an operator's successful calls                                                          |
| `source.Timing(duration)`            | Adds the time of an operator's calls or of each attempt of `algorithm.Iterations` to advance, including failures |
| `algorithm.Timed(duration)`          | Adds the time of each attempt of an algorithm to advance to its next state, including failures                   |
| `source.Observing(callback)`         | Passes each observation to a callback                                                                            |

To create a counter or a duration and place it in one step, call `configuration.Counting(target, out var counter)` or `configuration.Timing(target, out var duration)`. The target is an operator the configuration holds, and `Counting` takes `OperatorCountMetric.Candidates` to count candidates instead of calls. Candidates are counted only for operations that report candidate work: creation, evaluation, selection, crossover, mutation, refinement and replacement. Counting the candidates of an interceptor or a terminator throws. An algorithm also takes `algorithm.Iterations` as a target, and `Counting` takes `algorithm.Calls`. Both return a new configuration with the wrapper in place. Read the values after the run with `run.Result(counter).CurrentCount` and `run.Result(duration).CurrentDuration`.

## Retention

Retention decides which computed values a trace keeps. [Apply all four policies to the same observations](/guide/execution/observability-and-analysis#traces-and-retention).

| Retention                           | Keeps                                                                   |
| ----------------------------------- | ----------------------------------------------------------------------- |
| `TraceRetention.EveryObservation()` | Every value, the default for traces                                     |
| `TraceRetention.OnChange()`         | A value that differs from the previous one, the default for best-so-far |
| `TraceRetention.EveryNth(n)`        | Every n-th value                                                        |
| `TraceRetention.LatestOnly()`       | Only the latest value                                                   |

Each method creates a public record, such as `EveryNthRetention` with its `Interval`. Two policies with the same settings are equal. A policy of your own is a record that derives from `TraceRetention`.
