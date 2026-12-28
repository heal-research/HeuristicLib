# Configuration discovery and persistence

**In C#, construct and modify [configuration records](/guide/fundamentals/configurations) directly by default.** You get compile-time type checking, code completion and refactoring support. You can run the algorithm without a catalog or a document.

Use a **catalog** when your application needs to discover components at runtime. Use a **document** to save a search, exchange it with another application or keep an unfinished draft. When you build a document, the catalog produces the same typed records you would create in C#.

## Start with a working algorithm

Suppose you want to compare two mutation strengths on the four-dimensional Sphere problem. With the `HEAL.HeuristicLib` package installed, you can assemble the search directly.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/OverviewDocumentationSpecs.cs#overview-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/OverviewDocumentationSpecs.cs#overview-typed{csharp}

The Gaussian mutator changes one position with a strength of `0.1`. Use a `with` expression to try a second strength while keeping the original algorithm.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/OverviewDocumentationSpecs.cs#overview-with{csharp}

You can now [compare the two algorithms under the same budget](/guide/execution/experiments). If you later want to [save either algorithm](./persistence), export the existing record.

## Choose a starting point

An editor needs to find out which mutators to offer and which inputs to show for each one. It can ask the catalog for those details and record the user's choices in a document. A file loader can read a document directly. Select a route to see where each one joins the C# workflow.

<ConfigurationRoutes />

## Edit a setting by its document path

Suppose the editor knows the path of a setting from a [description](./descriptions). It can make the same change without hard-coding the mutator type. Add `using HEAL.HeuristicLib.Configuration;` to the imports, then export the original algorithm and edit the document.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/OverviewDocumentationSpecs.cs#overview-edit{csharp}

The path crosses the genetic algorithm's `Mutator` slot and selects the mutator's `MutationStrength` setting. The rebuilt algorithm has the same settings as the C# copy above. The original still uses `0.1`.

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
- **Compare many settings.** [Load an experiment grid](./grids) from a file.
- **Write a component.** [Expose your own configuration](/extend/configuration) and [describe custom settings](/extend/configuration-advanced).
- **Connect an editor or service.** [Exchange descriptions and documents with a client](/guide/interop/configuration).
