# Authoring discoverable configurations

You can [write an operator](/extend/writing-operators) and use it directly in C# without making it discoverable or serializable.

To let another application list, describe, build and save your component by name, give the configuration a stable identifier, declare its parameters and give it one public constructor that a catalog can call.

A host collects such types in a [configuration catalog](/guide/configuration/catalogs). This page covers what your type needs. [Advanced configuration authoring](/extend/configuration-advanced) adds type arguments that a document chooses and setting types of your own.

## Declare a discoverable configuration

This mutator moves a random coordinate up or down by `Step`, `Moves` times. It is an ordinary [single-candidate operator](/extend/writing-operators#implement-a-stateless-operator) with one attribute more:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#nudge-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#nudge-mutator{csharp}

`[Configuration("Example.NudgeMutator")]` opts the type into discovery. The attribute comes from `HEAL.HeuristicLib.Configuration` and only marks the type, so a component can opt in without using documents or catalogs itself. `[Parameter]` generates the declarations that a catalog reads. [Declaring parameters](/extend/declaring-parameters) shows the generated code, the package it needs and when to write the declarations by hand.

- **Keep the identifier stable.** A document stores the identifier, never a CLR type or assembly name. Renaming the class keeps saved documents valid, while changing the identifier breaks them. Identifiers are case-sensitive.
- **Start it with a prefix of your own**, such as your package name. Discovery fails when two types claim one identifier.
- **Opt in each concrete type.** The attribute is not inherited, so a derived configuration needs an identifier of its own. A catalog accepts public, concrete types that implement `IConfigurationNode`. For a generic type, the identifier names the generic definition.
- **Generating declarations does not opt in.** A record with `[Parameter]` and no `[Configuration]` supports [parameter paths](/guide/fundamentals/configurations#settings-by-path) and substitution, but no catalog lists it.

## Explain the component and its inputs

Editors can show a text for each entry and input. A source generator takes it from the `<summary>` of the type and of each public property that callers set in an initializer or through the constructor argument that supplies it, so `NudgeMutator` above needs no further code. It works for handwritten declarations too, in every project that references the [analyzer package](/extend/declaring-parameters#add-the-analyzer-package) and generates a documentation file:

```xml
<GenerateDocumentationFile>true</GenerateDocumentationFile>
```

- **Write for a reader who does not know the C# type.** Say what the value means, its unit and its expected range. The generator removes a leading "Gets" and leaves out `<remarks>`.
- **Refer to other settings with `<see cref="Step"/>`.** The text then names the document key in backticks. `<c>` and `<see langword="null"/>` become backticks too, and another type appears by its name.
- **Document a positional record with `<param>`** and a type argument that a document chooses with `<typeparam>`.
- **`<inheritdoc/>` works within your project** and supplies a whole summary. Inside a `<summary>`, or with a `path` other than `/summary`, it adds nothing. The texts of settings that a library base declares are included without it.

Without the package, or for a text that differs from the summary, declare it by hand. It takes precedence over the summary:

```csharp
[assembly: ConfigurationHelp(typeof(NudgeMutator), "Moves random coordinates up or down by `Step`.")]
[assembly: ConfigurationHelp(typeof(NudgeMutator), nameof(NudgeMutator.Step), "The distance of one move.")]
```

## Check what a catalog sees

A host discovers the library and your assembly. `Validate` checks every declaration the catalog holds. `Describe` shows the inputs of one entry:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#nudge-host-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#nudge-check{csharp}

The description lists the type's own inputs first, then the inherited ones:

| Input                    | Required | Default the description knows       |
| ------------------------ | -------- | ----------------------------------- |
| `Step`                   | Yes      | None                                |
| `Moves`                  | No       | `1`, from the constructor           |
| `MaxDegreeOfParallelism` | No       | `1`, from the inherited initializer |

`Validate` reports each declaration error under the entry's identifier, such as a constructor argument that matches no parameter. `Describe` throws for the same errors.

Expose only trusted assemblies. Describing a type reads its static parameter declarations, which runs its static initializers. Reading its defaults and building a document run its constructors and property initializers. Keep both free of side effects.

## Build and save it

A document names the type by its identifier and supplies settings. `Build` takes the slot that the result must fill, here any mutator for real vectors. `Export` writes back every effective setting:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#nudge-round-trip{csharp}

The writer emits compact JSON. Indented, `json` reads:

```json
{
  "version": 1,
  "root": {
    "type": "Example.NudgeMutator",
    "parameters": {
      "MaxDegreeOfParallelism": 1,
      "Moves": 1,
      "Step": 0.25
    }
  }
}
```

The document omits `Moves` and `MaxDegreeOfParallelism`, so construction applies the constructor default and the property initializer. [Configuration document format](/reference/configuration-format) describes the JSON. [Saving and loading configurations](/guide/configuration/persistence) covers the host side.

## Match the constructor to the parameters

A catalog constructs a configuration with its public constructor and then sets the remaining parameters through their declarations, as a `with` expression would. These rules decide which inputs a document must supply:

- **Exactly one public constructor takes only declared parameters.** Each argument initializes the declared parameter of the same name, ignoring case, and its type must accept that parameter's value. An argument of type `IReadOnlyList<T>` can initialize a list of `T` children. A public parameterless constructor also takes only declared parameters, so adding one makes the choice ambiguous.
- **An argument without a default makes its input required**, as for `Step`. An argument with a default makes its input optional, and descriptions show the default, as for `Moves`.
- **A parameter without an argument is optional**, unless its property is `required`. An omitted one keeps its property initializer.
- **Defaults are read from an instance.** A bound description constructs the type once, with an empty list, a zero value or null for each required argument, and reads the defaults from it. Let the constructor only assign its arguments, as [validation](/extend/writing-operators#check-your-own-settings) checks them later: a constructor that throws leaves the defaults unknown, and a default computed from a required argument is shown for the placeholder.
- **Use properties for required inputs.** Every `required` property needs a declared parameter. A required field is unsupported.
- **Nullable annotations decide whether a document may supply null.** The catalog reads them from the constructor argument, or from the property for an input without one. A required input can still accept an explicit null.
- **The constructor can still reject values.** `CheckBuild` decodes the settings without running constructors. When a constructor throws, `Build` reports its message at the definition's path, such as `root.Mutator`.

When an argument has a name of its own, name the parameter it initializes with `[ConfigurationArgument]`:

```csharp
public NudgeMutator([ConfigurationArgument(nameof(Step))] double distance, int moves = 1)
```

The attribute takes the case-sensitive document key. `Validate` reports an attribute that names no declared parameter, or one whose value the argument cannot receive. Without the attribute, `distance` matches no parameter and the type has no usable constructor.

## Values a document cannot hold

Discovery does not ensure that every value of an instance can be saved. A delegate or a `CancellationToken` is a runtime value that the host supplies when it starts a run. Descriptions give it the `runtime` shape, and export reports it. [Configurations that hold delegates](/guide/fundamentals/configurations#configurations-that-hold-delegates) explains the consequences.

A catalog converts booleans, text, characters, numbers and enumerations. A catalog that discovers the library also converts `CountOrFraction`, `RealVector`, `IntegerVector`, `BoolVector`, `Permutation`, `ObjectiveVector`, `TimeSpan` and lists of real numbers (`ValueArray<double>`). A setting of another type has the `unknown` shape until the catalog has a converter for it. [Add a setting type](/extend/configuration-advanced#add-a-setting-type) shows how to write one. Call `catalog.CheckExport(configuration)` to list what an instance cannot save.

## How compatibility queries see your type

A host asks which entries fit a slot before it builds anything, as [Finding compatible components](/guide/configuration/compatibility) shows. A query never constructs your type, so it relies on what the type declares:

- **Inherit `Supports` from a library base** so that a query can check execution support without an instance. `NudgeMutator` inherits it. A query for the mutator slot of a real-vector genetic algorithm that supplies the execution signature reports it as **Compatible**.
- **Your own `Supports` implementation or override** leaves execution support **Conditional**, even when the host supplies an execution signature. Check the configured instance before running it.
- **A required or non-nullable child** also leaves the match **Conditional**, because support depends on the child that the user selects.

## Next steps

- [Advanced configuration authoring](/extend/configuration-advanced) lets a document choose a type argument and teaches a catalog a setting type of your own.
- [Configuration document format](/reference/configuration-format) describes the JSON that documents and descriptions use.
- [Configuration catalogs](/guide/configuration/catalogs) shows how a host selects and restricts what it exposes.
