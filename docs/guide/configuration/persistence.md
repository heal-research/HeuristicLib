# Saving and loading configurations

Save a configuration graph as JSON and rebuild it in another process. The same format stores drafts that cannot be built yet, so a user can continue them later.

**Only some built-in components support persistence.** Check the [core catalog entries](./catalogs#discover-the-entries) for every component in your graph, including wrappers and defaults. For example, you can export a Gaussian mutator on its own. Calling `mutator.AppliedAtRate(0.5)` adds a `ChoosePerItemOperator` and a `NoChangeMutator`, neither of which the core catalog currently exposes.

The examples build a genetic algorithm for `IAlgorithm<RealVector>` that mutates one position with Gaussian noise of strength 0.1, for the four-dimensional Sphere problem.

::: details Namespaces for the examples
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#imports{csharp}
:::

## Save a configuration graph

Start with an algorithm constructed in C# as usual.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#persistence-save{csharp}

If you already have an algorithm, start here. Create a catalog that includes its components, check that it can export the graph and write the document as JSON.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#persistence-export{csharp}

`Export` captures the effective settings of the graph as a document, including the defaults the algorithm received, such as its tournament selector and its mutation rate. The saved search therefore does not depend on the defaults of the library that loads it. A configuration that several slots hold becomes a named definition, so the link survives.

`CheckExport` reports what this catalog cannot save, at the path of each node, without throwing. `Export` throws an `InvalidOperationException` instead. Saving depends only on the catalog, not on run validation. A graph with a population of zero can be saved and loaded again for repair.

Some values exist only in the running process. A `CancellationTokenTerminator` holds a cancellation token, and some settings hold callbacks. For an algorithm with that terminator, `CheckExport` reports `Terminator.CancellationToken` for the token and `Terminator`, because the core catalog does not expose that terminator. A setting type without a conversion in the catalog cannot be saved either.

A document does not store type arguments, except those that a component lets you [select by name](./descriptions#choose-a-type-by-name). Loading infers them again from the slots and children. `CheckExport` therefore reports each component whose type would change or could not be inferred. For example, `algorithm.Sharing(new TournamentSelector<RealVector>(2))` shares a selector that the algorithm does not use. The `Shared` list accepts any configuration, so nothing in the document says that this selector works on real vectors:

```text
Shared[0]: a document cannot restore TournamentSelector<RealVector>. Cannot infer TCandidate for 'TournamentSelector'.
```

Sharing `algorithm.Selector` works, because its use in the algorithm determines the type.

## Load it

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#persistence-load{csharp}

`Read` parses the JSON without a catalog. `Build` then checks and constructs the document, as [Constructing configurations](./construction) describes. The loaded algorithm equals the saved one. The loading process needs a catalog that exposes every saved identifier and converts every saved setting.

The root type you request when loading also matters. `CheckExport` assumes that you request the exact type of the saved root, which determines all its type arguments. A less specific root type can leave some of them open. An empty `CycleAlgorithm` has no children from which to infer its search state. Building it as `IAlgorithm<RealVector>` leaves that type unknown. Supply the search state as well, for example with `IAlgorithm<RealVector, PopulationState<RealVector>>`. This lets you reopen the draft. The cycle still needs at least one algorithm before it can run.

If another application will load the file, use `CheckBuild` with that application's catalog and root type before saving.

## Save a draft

A document that cannot be built yet can still be saved. Write it directly instead of exporting a graph:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#persistence-draft{csharp}

`Write` produces compact JSON and sorts the setting keys and definition identifiers ordinally. Indented for reading, the draft is:

```json
{
  "version": 1,
  "root": {
    "type": "GeneticAlgorithm",
    "parameters": {
      "Mutator": {
        "$ref": "mutation"
      },
      "PopulationSize": 50
    }
  },
  "definitions": {
    "mutation": {
      "type": "RealVector.GaussianMutator",
      "parameters": {
        "MutationStrength": 0.1,
        "Positions": 1
      }
    }
  }
}
```

- `version` is the format version. Only version `1` can currently be built.
- `root` holds the root definition. `definitions` holds the named definitions and is omitted when there are none.
- A definition has a `type`, which is a catalog identifier, and optional `parameters`.
- `{"$ref": "mutation"}` links to the named definition `mutation`.

Reading keeps unknown types, unknown settings and broken references, so a user can repair a draft or open it with a larger catalog. Reading rejects extra envelope fields and duplicate keys. Use `ValidateReferences` and `CheckBuild` to find what is missing.

## Numbers that keep their kind

A JavaScript client can rewrite `1.0` as `1`. The writer therefore tags values whose kind would otherwise be lost. A fraction of all positions, `Positions` set to `1.0`, is written as `{"$real":"1"}`, while the count `1` stays the plain number `1`. Integers beyond JavaScript's safe range use `$integer`, decimals use `$decimal`, and infinities, NaN and negative zero use `$real`.

A document stores a value independently of the setting that receives it. A draft can hold `256` for a `byte` setting. `CheckBuild` reports the out-of-range value at that setting's path. The [configuration document format](/reference/configuration-format) lists every encoding and how each setting type reads it.

## Keep the library version with the file

The document format is experimental. HeuristicLib does not migrate documents between format versions, and a document in a newer format can fail to parse in an older library. A document with another version number can still be read and edited, but `CheckBuild` reports it at `version`. Store the library version next to saved documents.

A document saves configurations only. It does not save problems, data sets or experiments. A substitution is never stored. Save the configuration that it produced instead.

## Next step

- [Build and save a search](/examples/configuration) follows the whole route in one program, from the catalog to a run on the Sphere problem.
- [Integrating external applications](/guide/interop/configuration) connects an editor or a client in another language.
