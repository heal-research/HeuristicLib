# Publish results to other programs

Let a web page, a notebook in another language or a monitoring tool follow a run. Your application names the results that such programs may read. Each one becomes a table of typed columns, and a program that reads again receives only what it needs to update its copy.

Inside your application, keep reading results with [`run.Result(analyzer)`](./running-algorithms#read-run-bound-results). It gives you the .NET types, such as the best candidate itself.

## Name the tables

Create the analyzers as usual, then list what to publish. This application publishes the quality curve of a tour and the best tour so far:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/PublishedResultDocumentationSpecs.cs#published-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/PublishedResultDocumentationSpecs.cs#published-tables{csharp}

- `ToTable("quality")` has one row for each retained point, with the columns `evaluations` and `quality`.
- `ToLatest` has at most one row, the latest point. Its second argument computes that row when a program reads a new point, and all readers of the run share it. Compute a value there if several columns need it.

The tables belong to one problem, because the problem says whether a smaller or a larger objective value is better. Create one `ResultProjections` for each problem of an experiment. They can share the analyzers.

### Describe them before a run

A program can learn the names and columns before any run exists:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/PublishedResultDocumentationSpecs.cs#published-descriptions{csharp}

```console
quality.evaluations: Integer
quality.quality: Real Minimize
tour.stops: Structured Permutation
tour.length: Real Minimize
```

## Open the tables of a run

Pass the analyzers to `CreateRun` yourself, in the order that [their clocks need](./observability-and-analysis#put-two-traces-on-the-same-axis). Then open the run:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/PublishedResultDocumentationSpecs.cs#published-open{csharp}

`Open` fails if the run solves another problem or does not hold one of the analyzers. For an experiment, open each `trial.Run`. Open a run once and keep the returned object as long as programs read from it.

## Read what is new

Every table follows one rule. Keep the first `page.Keep` rows, drop the others, then append the rows of the page. Send `page.Next` back with the next read:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/PublishedResultDocumentationSpecs.cs#published-client{csharp}

A growing curve keeps all rows. A trace that replaces its latest entry keeps all but one. A table without an order that lasts, such as a summary, sends all rows again after a change. The program does not have to know which kind it reads.

Read at any time and from any thread:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/PublishedResultDocumentationSpecs.cs#published-follow{csharp}

- **One read is one state.** The rows of a table belong together after each read. Two tables are read at different moments, so put values that belong together into one row.
- **The last read comes after the end.** Read `run.LifecycleState` first and the tables second. If the state was already final, the rows are complete. A run that stops or fails keeps its rows.
- **A cursor belongs to the opened tables that returned it.** After a restart of the application, or for another run, an old cursor receives all rows. A program needs no special case for this.

The pages are .NET objects. How they reach another process is up to your application, for example as JSON from a web server. Real numbers can be infinite or not a number, which plain JSON cannot hold.

## Choose the columns

A trace or a summary has values that only you can name, so give it columns:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/PublishedResultDocumentationSpecs.cs#published-trace{csharp}

| Column       | Holds                                                                                           |
| ------------ | ----------------------------------------------------------------------------------------------- |
| `Integer`    | Whole numbers, such as counts                                                                   |
| `Real`       | Real numbers, with an optional direction for an objective value                                 |
| `Objectives` | One real column for each objective, with the directions of the problem                          |
| `Text`       | Text, with an optional format that tells a program how to read it, such as `infix`              |
| `Structured` | A value with a [converter](/extend/configuration-advanced#add-a-setting-type), such as a vector |

The library has converters for permutations and for integer, real and Boolean vectors. Publish a formula as text.

The functions of `ToTable` and the row function of `ToLatest` run on the thread that reads. An exception reaches that reader, and the run continues. The rows of a summary are read while recording waits, so return copies of what a later update can change.

## Next steps

- [Analysis of algorithm runs](./observability-and-analysis) shows what you can record.
- [Observations and clocks](/extend/observations-and-clocks#publish-the-result) publishes the result of an analyzer you wrote.
- [Compare runs](./experiments) applies the same analyzers to many trials.
