# Configuration documents

A configuration document records choices as data: the configurations to use, their settings and the links between them. Use it for a draft that is still missing parts and for edits that come from a user interface or a file.

The examples build a genetic algorithm for `IAlgorithm<RealVector>` that mutates one position with Gaussian noise of strength 0.1, for the four-dimensional Sphere problem.

::: details Namespaces for the examples
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#imports{csharp}
:::

## Write a draft

A document has a root definition and optional named definitions. A definition names a catalog identifier and holds settings and children by their document keys. This draft chooses the genetic algorithm with a population of 50 and links its mutator to a named Gaussian mutator:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#documents-draft{csharp}

Collection expressions create the immutable maps. Values convert from C# numbers, Boolean values, characters and text. An integer stays an integer and a `double` becomes a real, so `1` and `1.0` remain different values.

The draft is incomplete. The algorithm has no creator or crossover, and the mutator has no strength. A document needs no catalog. It can name types and settings that the current host does not know, and they survive editing and saving.

## Edit by path

`WithParameterValue` returns a changed copy. A path follows children and references from the root:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#documents-edit{csharp}

- `Mutator.MutationStrength` passes through the reference, so the edit changes the `mutation` definition. Every slot that links to it sees the change.
- Reading the last step of a path returns what that slot stores. `link` is the reference to `mutation`, not the mutator. `strength` is the real `0.1`.
- Replacing `Mutator` itself rewires only that slot and leaves the `mutation` definition in the document.
- A path can index a list, such as `Algorithms[1].Mutator` in a cycle.
- A path can only end in a child that exists. `Creator.MaxDegreeOfParallelism` fails until the draft has a `Creator`, so set the child first.
- `WithoutParameterValue` removes a key or a list entry. `WithDefinition` and `WithoutDefinition` add, replace and remove named definitions.

## Omit a key or set null

An omitted key and an explicit null mean different things:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#documents-null{csharp}

`unlimited` builds an algorithm without a generation limit, because `MaximumGenerations` accepts null. `defaultLimit` builds one with the default limit of 1000 generations. In the same way, omitting `PopulationSize` gives a population of 100. A setting that does not accept null, such as `PopulationSize`, rejects an explicit null when the document is checked.

## Reuse a definition

Every slot that references a named definition receives the same configuration instance when the document is built. An equal definition written inline in two slots builds two separate instances that compare equal. This is the node identity that [configurations](/guide/fundamentals/configurations#the-configuration-graph) describes for the configuration graph.

One instance does not mean one executor for the whole run. A cycle, for example, creates new executors in each turn. To keep one executor across the turns, list the configuration in the `Shared` input of a `SharingAlgorithm`, as [sharing executors](/guide/fundamentals/configurations#sharing-executors) explains.

## Check the links

A definition can go missing while a user edits a document. `ValidateReferences` finds missing links and cycles in all definitions, including unused ones:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#documents-references{csharp}

The report reads `root.Mutator: Missing definition 'mutation'.` Removing a definition keeps the references to it, so a user can repair them. Reading a saved document keeps broken references too.

A document without reference errors can still fail to build. The catalog checks types, keys and values during [construction](./construction).

## Compare documents

Documents are values. Maps compare by their entries, regardless of insertion order. Lists keep their order. Definition identifiers are part of the document, so renaming a definition gives a different document even if it builds the same graph.

## Next step

[Construct the configuration](./construction) once the document names a creator and a crossover.
