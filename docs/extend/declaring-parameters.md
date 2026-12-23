# Declaring parameters

Mark the settings and children of your configuration with `[Parameter]`. The [analyzer package](#add-the-analyzer-package) then generates the declarations that the library reads.

A property alone is visible only to your own code. Its declaration tells the library how to read the property by name and how to copy the configuration with another value. These features depend on it:

- [Validation](/guide/fundamentals/invariants-and-validation) checks the declared children and reports the declared setting that has to change.
- [Substitution](/guide/fundamentals/configurations#rewriting-a-graph-with-substitute), including every analyzer, reaches a child only through its declaration.
- [Parameter paths](/guide/fundamentals/configurations#settings-by-path) and [experiments](/guide/execution/experiments) read and change settings by name.
- [Catalogs and documents](/extend/configuration) describe, build and save the declared inputs.

A configuration without settings and children needs no declarations.

## Mark the properties

Make the record `partial` and mark every public init property. This mutator moves a random coordinate up or down by `Step`, `Moves` times:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#nudge-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#nudge-mutator{csharp}

`[Parameter]` is in the `HEAL.HeuristicLib.Execution` namespace. `[Configuration]` is independent of it. It lists the type in [catalogs](/extend/configuration) and can be left out.

On a positional record, mark the property of the record parameter with `[property: Parameter]`:

```csharp
public sealed partial record ForwardingEvaluator([property: Parameter] IOperator<Evaluation, RealVector> Inner)
```

The generator accepts a top-level public or internal partial record that implements `IConfigurationNode`. Its base must offer an overridable `GetParameters()`, as every library base does. `HLib0009` reports a record or property that the generator cannot handle and states the reason.

## What the generator adds

The generator writes a second part of the same record. For `NudgeMutator` it adds this code, shown here with short type names:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringHandwrittenDeclarations.cs#nudge-handwritten-declarations{csharp}

- **One descriptor for each marked property**, named after it with the suffix `Parameter`. It holds the name, a function that reads the value and a function that copies the record with another value. The original record stays unchanged.
- **The static `Parameters` list** holds the type's own descriptors. A catalog reads it without creating an instance. `new` hides the list of the base.
- **`GetParameters()`** returns the inherited parameters first, here `MaxDegreeOfParallelism` of the single-candidate base, and then the type's own.

The type of a property selects its descriptor:

| Property type                                                                            | Descriptor         | Meaning                                                        |
| ---------------------------------------------------------------------------------------- | ------------------ | -------------------------------------------------------------- |
| One configuration, such as `IOperator<Mutation, RealVector>` or an algorithm             | `Parameter`        | A child. Validation and substitution continue into it.         |
| Plain data, such as a number, a string, an enumeration, `RealVector` or a record of data | `SettingParameter` | A setting. It holds no configuration, so nothing looks inside. |

The descriptors are ordinary members that your code can use. `NudgeMutator.StepParameter.With(mutator, 0.5)` returns a copy with another step. A [check of your own](/extend/writing-operators#check-your-own-settings) passes a descriptor to `Require` to name the setting at fault.

The generated file is part of your compilation. In Visual Studio and Rider, **Go to Definition** on `NudgeMutator.StepParameter` opens it. To write it to disk, set `EmitCompilerGeneratedFiles` to `true` in the project file and build. The file is then below `obj`, in the `generated` folder.

## Write the declarations by hand

The generated code uses only public API, so you can write it yourself, as the library does for its own components. Do this when you do not use the analyzer package, or when a property could hold configurations that a setting would hide from validation and substitution:

- A list of child configurations. Declare it with `ListParameter`.
- References to existing nodes. Declare them with `ReferenceListParameter`.
- A value typed by a type parameter. Declare it with `SettingParameter` when it holds data.
- A delegate, or an interface, abstract type or `object` that is not a configuration. Declare it with `Parameter`.

Write them by hand also when a child runs under another execution or search space than its owner, as in [Resolve an operator under another objective](/extend/writing-operators#resolve-an-operator-under-another-objective).

One record uses one of the two ways. The generator does not add to a record that declares `Parameters` or `GetParameters()` itself. Follow the pattern of the generated code:

- **Name each descriptor after its parameter with the suffix `Parameter`.** A catalog cannot run the static initializers of an open generic type, so it finds a generic configuration's parameters by these names and the descriptors' types.
- **Use `nameof` for the parameter's name**, because paths address the parameter by it.
- **Declare the static `Parameters` list after its descriptors.** Static initializers run in textual order, so a list declared earlier holds null.
- **Return the inherited parameters first** from `GetParameters()`.
- **Keep the static list and `GetParameters()` in agreement.** Construction from a document reads the static lists, while export reads `GetParameters()`. `catalog.CheckExport(configuration)` reports a parameter that only one of them holds.

[Write a composition](/extend/writing-compositions#declare-children-with-a-specific-part) and [Write wrappers](/extend/writing-wrappers) show handwritten declarations. [Optional parameter generation](/contributing/architecture/operator-implementation#optional-parameter-generation) lists the complete rules of the generator.

## Add the analyzer package

The optional `HEAL.HeuristicLib.Analyzers` package generates the declarations for `[Parameter]` properties and checks configuration code. Reference it next to `HEAL.HeuristicLib`, with the same version:

```xml
<PackageReference Include="HEAL.HeuristicLib" Version="VERSION" />
<PackageReference Include="HEAL.HeuristicLib.Analyzers" Version="VERSION" PrivateAssets="all" />
```

The package is a development dependency. `PrivateAssets="all"` keeps its tools in your project, so they do not flow to projects or packages that depend on it. The core package works without it, including catalogs and documents.

The tools need Roslyn 5.9 or later, as shipped with the .NET SDK 10.0.400. An older compiler skips them and reports warning `CS9057`. Code using `[Parameter]` then fails to compile with `CS0246`, because the generator supplies the attribute itself.

| Diagnostic | Severity | Reports                                                                                               |
| ---------- | -------- | ----------------------------------------------------------------------------------------------------- |
| `HLib0001` | Error    | A child configuration resolved outside the scope. The IDE offers **Resolve child through the scope**. |
| `HLib0003` | Error    | A configuration member changed outside construction                                                   |
| `HLib0004` | Warning  | A stored member that the returned parameters omit                                                     |
| `HLib0005` | Warning  | A `GetParameters()` override that does not call `base.GetParameters()`                                |
| `HLib0009` | Error    | A record or property that the generator cannot handle, with the reason                                |

## Next steps

- [Write an operator](/extend/writing-operators) or [an algorithm](/extend/writing-algorithms) that uses its parameters.
- [Authoring discoverable configurations](/extend/configuration) makes your component available to catalogs and documents.
