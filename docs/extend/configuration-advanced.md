# Advanced configuration authoring

Make a generic configuration discoverable, let a document choose one of its type arguments by name, and teach a catalog a setting type of your own. The examples extend the nudge mutator of [Authoring discoverable configurations](/extend/configuration), which covers identifiers, constructors and parameter declarations.

## Generic configurations

A generic configuration needs no extra declaration when a slot or its children determine its type arguments. `PipelineOperator<TOperation, TCandidate>` has the single identifier `PipelineOperator`, and the catalog closes both arguments from the slot that the pipeline fills. A wrapper that accepts an `IAlgorithm<TCandidate, TSearchState>` child can take its search state from that child when the slot names only the candidate. A shared definition takes its type arguments from its typed uses elsewhere in the graph.

Inference follows a few rules that shape how you declare type parameters:

- **Closed types fit by CLR assignability.** An `IConfigurationNode<AdaptedScale>` fits an `IConfigurationNode<IAdaptation>` slot, because the node's type parameter is covariant and `AdaptedScale` implements `IAdaptation`. This holds for inline and referenced children alike.
- **Open types match type arguments exactly.** Inference does not search for a common base type through variance. It does not infer an argument from an array element type either, so declare a slot as `IReadOnlyList<TCandidate>` rather than `TCandidate[]`.
- **A document does not store inferred arguments.** In C#, a slot of a covariant contract such as `IVariant<object>` also accepts a `GenericVariant<string>`. A document would rebuild it as `GenericVariant<object>`, so `CheckExport` reports that instance and `Export` throws.
- **Some constraints remain open until construction.** A candidate query can leave constraints such as `class`, `struct`, `new()` or a constraint involving another type parameter unresolved. Check a completed document with `CheckBuild`.
- **Name each parameter descriptor `<Name>Parameter`.** A catalog cannot run the static initializers of an open generic type. It finds the parameters of `PipelineOperator<TOperation, TCandidate>` through the descriptors' names and types, including inherited ones such as `ChildOperatorsParameter`. Generated declarations follow this convention. [Write the declarations by hand](/extend/declaring-parameters#write-the-declarations-by-hand) lists the other conventions.

## Let a document choose a type argument

When no input determines a type argument, mark it with `[ConfigurationChoice]`. A document then selects it by name from the types marked with `[ConfigurationOption]`. Here a type supplies the direction of a nudge through a static member:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringAdvancedDocumentationSpecs.cs#advanced-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringAdvancedDocumentationSpecs.cs#nudge-directions{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringAdvancedDocumentationSpecs.cs#directed-nudge-mutator{csharp}

A document sets `Direction` like a text setting:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringAdvancedDocumentationSpecs.cs#directed-nudge-document{csharp}

The catalog builds a `DirectedNudgeMutator<EitherDirection>`. Exporting it writes the option name, never the CLR type:

```json
{
  "version": 1,
  "root": {
    "type": "Example.DirectedNudgeMutator",
    "parameters": {
      "Direction": "Either",
      "MaxDegreeOfParallelism": 1,
      "Step": 0.5
    }
  }
}
```

- **A choice is a required text setting.** Its description lists the names of the options that satisfy the constraints, here `Either` and `Increase`. `CheckBuild` reports another name at `root.Direction`.
- **Use a choice only for an argument that no input determines.** `Validate` reports a choice whose type argument a setting also mentions. A child slot can mention it, as the `Receiver` of an `ObservedOperator` does, and then accepts only children that agree with the choice. Prefer an ordinary setting, such as an enumeration, when the code can select the behavior at run time. The direction above is a static abstract member, which only a type argument can supply.
- **A catalog never constructs an option.** It uses the option's type as the type argument. Discovery finds public options in the selected assemblies, as it finds configurations.
- **Keep option names unique within a choice.** An option serves every choice whose constraints it satisfies, and options of different choices can share a name. The choice key must be a parameter name, without dots or brackets, and differ from the configuration's other inputs.
- **A generic option closes from the constraints.** `CountedAlgorithm` declares `[ConfigurationChoice("Observation")]`. Its option `Calls` is the generic `AlgorithmCallObservation<TCandidate, TSearchState>`, which the catalog closes once the candidate and search state are known. The constraints must determine every type argument of the option unambiguously, and the result must agree with any binding that the slot supplies.

`catalog.Options` maps each option type to its name. `catalog.WhereOption((name, _) => name != "Increase")` returns a catalog that excludes that option from descriptions, construction and export. `Build` also rejects a child that a constructor supplies with an excluded option. Restricting configurations with `Where` keeps every option. Call `Validate()` after filtering to find a choice that has no option left.

## Add a setting type

A catalog needs a converter for a setting type beyond the built-in conversions. This range holds the smallest and largest step of a nudge:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringAdvancedDocumentationSpecs.cs#step-range-converter{csharp}

The generator declares `Steps` as a setting without knowing about the converter:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringAdvancedDocumentationSpecs.cs#range-nudge-mutator{csharp}

The converter carries `[ConfigurationConverter]` from `HEAL.HeuristicLib.Configuration`, so every catalog that discovers its assembly saves and restores the range:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringAdvancedDocumentationSpecs.cs#range-nudge-round-trip{csharp}

Indented, `json` reads:

```json
{
  "version": 1,
  "root": {
    "type": "Example.RangeNudgeMutator",
    "parameters": {
      "MaxDegreeOfParallelism": 1,
      "Steps": {
        "Maximum": 0.5,
        "Minimum": -0.5
      }
    }
  }
}
```

### Implement the converter

- **`Describe` returns the shape** that descriptions show, here an object with two real fields. [Descriptions](/reference/configuration-format#descriptions) lists the shapes.
- **`Encode` writes a non-null value.** The catalog handles null itself, so an encoder must not return `ConfigurationValue.Null`. For a value that a document cannot hold, throw one of the exceptions listed for `Decode`. Saving then reports the message, and descriptions and schemas leave out such a default.
- **`Decode` validates the representation.** For invalid data, throw `ArgumentException`, `InvalidOperationException`, `FormatException`, `OverflowException` or `KeyNotFoundException`. Checks report the message at the setting's path, such as `root.Steps: expected a real number.`, so write it for the person who edits the document. Leave out the parameter name of an `ArgumentException`, because .NET appends it to the message. An `OverflowException` has the code `value-out-of-range` and the others have `invalid-value`. Other exceptions propagate, including cancellation.
- **Read numbers in the kind you describe.** A JavaScript client can write `2.0` as `2`. Where the shape is real, the catalog passes that integer to `Decode` as a `ConfigurationValue.Real`, so the example needs no case for integers.
- **Check only the representation.** A rule about the meaning, such as a minimum no larger than the maximum, belongs in the configuration's [own validation](/extend/writing-operators#check-your-own-settings).

Before calling `Decode`, the catalog uses the shape in two ways:

- **It converts integers to the described kind.** An integer becomes a real where the shape is real and a `double` represents it exactly. It becomes a decimal where the shape is decimal and the integer is in range. This includes the items of a sequence and the described fields of an object. In a `Choice`, it applies only when all alternatives that the value fits agree on the kind. Between a list of texts and a list of reals, `[1, 2]` fits only the reals. An object fits an alternative even when fields are missing. `CountOrFraction` accepts an integer both ways, so `1` stays a count.
- **It checks the items of a sequence.** An item that does not fit the element shape is reported at its index, such as `Target[0]`.

`Decode` still checks everything else, such as the number of items or the fields of an object. An integer that does not convert exactly arrives unchanged, unless it is a list item that the catalog has already reported.

### Register the converter

Mark a public, concrete, nongeneric class that has a public parameterless constructor with `[ConfigurationConverter]`. One class can convert several setting types. Discovery creates one instance before any filtering and shares it with every catalog derived from the result, so keep the converter immutable and thread-safe. Discovery fails when a converter cannot be created or when two converters claim one setting type.

Register a converter that needs constructor arguments, or one outside the scanned assemblies, with `catalog.WithConverter(converter)`. Use the returned catalog for description, construction and export. The original catalog stays unchanged, and filtering the returned one keeps the converter.

- **Register the exact declared type.** For a nullable setting, register its underlying type. The catalog handles null.
- **Built-in and discovered conversions are fixed.** `WithConverter` rejects a type the catalog already converts, as well as configurations, enumerations and runtime values.

Generating a declaration never looks for converters. Whether a host can save and rebuild a setting depends on the converters of its catalog. Check the `Shape` of the described setting and call `catalog.CheckExport(configuration)` on an instance.

## Next steps

- [Configuration document format](/reference/configuration-format) describes how documents encode values and how descriptions encode shapes.
- [Finding compatible components](/guide/configuration/compatibility) shows how hosts query generic configurations for a slot.
- [Inspecting configurations](/guide/configuration/descriptions) shows how a host reads the choices and shapes this page declares.
