# Configuration system

Choose an algorithm and its operators in C#, let a user choose them in an editor, or reopen a search from a file. All three paths give you a configuration graph you can run on a problem.

## Start with a working algorithm

Suppose you want to compare two mutation strengths on the four-dimensional Sphere problem. With the `HEAL.HeuristicLib` package installed, you can assemble the search directly.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/OverviewDocumentationSpecs.cs#overview-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/OverviewDocumentationSpecs.cs#overview-typed{csharp}

The Gaussian mutator changes one position with a strength of `0.1`. If you already know the settings and types, you can keep working in C# and [change the configuration](/guide/fundamentals/configurations#change-the-configuration) directly.

Now imagine an editor that lets someone pick a mutator and adjust its settings. How does it know which operators to offer, what inputs to show or whether a draft is complete?

## Choose a starting point

A **catalog** tells the editor which components the application makes available. A **document** records the user's choices, even while required inputs are missing. When the choices are complete, the catalog can build the **configuration graph** that HLib uses for a run.

<ConfigurationRoutes />

## Edit a setting by its document path

An editor can start from the working algorithm. Export it to a document, change the strength to `0.25` and construct the second algorithm.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/OverviewDocumentationSpecs.cs#overview-edit{csharp}

The path crosses the genetic algorithm's `Mutator` slot and selects the mutator's `MutationStrength` setting. The original algorithm still uses `0.1`. The two algorithms can now be [compared under the same budget](/guide/execution/experiments).

If the editor starts empty, it can [ask for compatible components](./compatibility) before creating any algorithm. The [complete example](/examples/configuration) follows that route from selection to a run and a saved search.

## What does each object represent?

| Question                             | Object                    | Example                                                     |
| ------------------------------------ | ------------------------- | ----------------------------------------------------------- |
| What does the application offer?     | Catalog                   | The selected algorithms and operators                       |
| What inputs does a component expose? | Configuration description | The genetic algorithm's settings and child slots            |
| What belongs in this slot?           | Parameter description     | A mutation operator for real vectors                        |
| Which component did the user select? | Configuration definition  | `RealVector.GaussianMutator` and its inputs                 |
| What did the user enter?             | Configuration value       | A strength of `0.25`                                        |
| What can the editor save?            | Document                  | The root definition and any named definitions it references |
| What can I pass to a run?            | Configuration graph       | A `GeneticAlgorithm<RealVector>` and its operators          |
| What performs the work?              | Executor                  | The runtime object that applies the mutation during a run   |

## Where to go next

- **Build a search from user input.** [Create a catalog](./catalogs), [inspect its entries](./descriptions) and [find compatible components](./compatibility).
- **Work with a draft.** [Edit a document](./documents), [check and build it](./construction) or [save and load it](./persistence). The [JSON format](/reference/configuration-format) is experimental.
- **Write a component.** [Expose your own configuration](/extend/configuration) and [describe custom settings](/extend/configuration-advanced).
- **Connect an editor or service.** [Exchange descriptions and documents with a client](/guide/interop/configuration).
