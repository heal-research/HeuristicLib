# Declaring parameters

Mark the settings and children of your configuration with `[Parameter]`. A source generator in the [analyzer package](#add-the-analyzer-package) then writes the declarations that the library reads.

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

`[Parameter]` is in the `HEAL.HeuristicLib` namespace. `[Configuration]` is independent of it. It lists the type in [catalogs](/extend/configuration) and can be left out.

On a positional record, mark the property of the record parameter with `[property: Parameter]`:

```csharp
public sealed partial record ForwardingEvaluator([property: Parameter] IOperator<Evaluation, RealVector> Inner)
```

The generator accepts a top-level public or internal partial record that implements `IConfigurationNode`. A base record must offer an overridable `GetParameters()`, as every library base does. `HLib0009` reports a record or property that the generator cannot handle and states the reason.

## What the generator adds

The generator writes a second part of the same record. For `NudgeMutator` it adds this code, shown here with short type names:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringHandwrittenDeclarations.cs#nudge-handwritten-declarations{csharp}

- **One `Parameter<TOwner, TValue>` descriptor for each marked property**, named after it with the suffix `Parameter`. It holds the name, a function that reads the value and a function that copies the record with another value. The original record stays unchanged.
- **The static `Parameters` list** holds the type's own descriptors in the order of the properties in source. A catalog reads it without creating an instance. `new` hides the list of the base.
- **`GetParameters()`** returns the inherited parameters first, here `MaxDegreeOfParallelism` of the single-candidate base, and then the type's own.

The property's declared type tells `Parameter` how to treat the value:

- **A child** is a single configuration, such as an `IOperator<Mutation, RealVector>`, or each element of a `ValueArray` of configurations. Validation and substitution visit it.
- **A setting** is any other value, such as a number, a string, an enumeration, a `RealVector`, a record of data or an `IEqualityComparer<T>`. Walks stop there.
- **A value typed by a type parameter**, such as a `TCandidate` or a `ValueArray<TCandidate>`, is a setting too, even when `TCandidate` is a configuration. The generator sets `StopsWalk = true` on its descriptor. `HLib0009` reports a type parameter constrained to a configuration, whose [descriptor you write yourself](#write-the-declarations-by-hand).
- **A delegate**, such as a `Func<double>`, can create configurations that no walk can see. When a substitution does not find its target, its error therefore names the delegate. For the same reason, a run cannot tell that an analyzer was never placed, so reading its result gives an empty result instead of an error.

### Accept null

For a nullable reference type, such as `ITrigger?`, the generator also sets `IsNullable = true` on the descriptor. Without it, setting the parameter to null [by path](/guide/fundamentals/configurations#settings-by-path) is an error. A nullable value type, such as `int?`, accepts null without it. The type of the property alone decides, so declare the property nullable when it accepts null.

The descriptors are ordinary members that your code can use. `NudgeMutator.StepParameter.With(mutator, 0.5)` returns a copy with another step. A [check of your own](/extend/writing-operators#check-your-own-settings) passes a descriptor to `Require` to name the setting at fault.

The generated file is part of your compilation. In Visual Studio and Rider, **Go to Definition** on `NudgeMutator.StepParameter` opens it. To write it to disk, set `EmitCompilerGeneratedFiles` to `true` in the project file and build. The file is then below `obj`, in the `generated` folder.

## Write the declarations by hand

The generator cannot write the declaration of every property. Write the descriptor yourself for:

- References to configurations that live elsewhere in the graph, such as the ones a `SharingAlgorithm` shares. Declare them with `ReferenceParameter`. A walk does not visit them as children, and a substitution keeps each one naming the same configuration.
- Children in a `ValueArray<IConfigurationNode>`. The element type does not show whether the list holds children or references, so declare it with `Parameter` or `ReferenceParameter`.
- Children typed by a type parameter, such as a `TChild` or a `ValueArray<TChild>` with a constraint on `TChild`.
- Other collections that hold configurations or delegates, or that have no element type, such as an `ArrayList`. Set `StopsWalk = true` when the configurations in it are not part of the graph.
- A delegate that never creates configurations, when walks should not report it. Set `StopsWalk = true`. Substitution errors then do not name the delegate, and a run detects an analyzer that was never placed. Export reports the delegate either way, because a document cannot hold it.
- A child that runs under another execution or search space than its owner, as in [Resolve an operator under another objective](/extend/writing-operators#resolve-an-operator-under-another-objective).

### Declare single properties by hand

Mark every public init property with `[Parameter]`, also those with a handwritten descriptor. Combining both ways needs C# 14, the default for .NET 10. The generator uses each public static descriptor that is named after its property with the suffix `Parameter`, and writes the others. Here it writes `RepetitionsParameter`, `MutatorsParameter`, the `Parameters` list and `GetParameters()`:

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/AuthoringDocumentationSpecs.cs#mutation-plan{csharp}

### Declare the whole record by hand

The generated code uses only public API, so you can write all of it yourself. Do this when you do not use the analyzer package, or when a parameter has another name than its property. The generator does not add to a record that declares `Parameters` or `GetParameters()` itself. Follow the pattern of the generated code:

- **Name each descriptor after its parameter with the suffix `Parameter`.** A catalog cannot run the static initializers of an open generic type, so it finds a generic configuration's parameters by these names and the descriptors' types.
- **Use `nameof` for the parameter's name**, because paths address the parameter by it.
- **Set `IsNullable = true` when the property has a nullable reference type**, as in `new(nameof(Refiner), …) { IsNullable = true }`. Otherwise the parameter rejects null when it is set by path or loaded from a document through its property.
- **Set `StopsWalk = true` for a value typed by a type parameter, such as a candidate, and wherever else walks should stop at a configuration or a delegate.** Otherwise walks enter or report it.
- **Declare a list of children as a `ValueArray`.** A descriptor for another list of configurations throws when it is first used.
- **Declare the static `Parameters` list after its descriptors.** Static initializers run in textual order, so a list declared earlier holds null.
- **Return the inherited parameters first** from `GetParameters()`.
- **Keep the static list and `GetParameters()` in agreement.** Construction from a document reads the static lists, while export reads `GetParameters()`. `catalog.CheckExport(configuration)` reports a parameter that only one of them holds.

[Optional parameter generation](/contributing/architecture/operator-implementation#optional-parameter-generation) lists the complete rules of the generator.

## Add the analyzer package

The generator is part of the optional NuGet package `HEAL.HeuristicLib.Analyzers`. The package also contains analyzers that report common mistakes in configuration code, such as a child resolved outside the scope, and code fixes for some of them. Reference it next to `HEAL.HeuristicLib`, with the same version:

```xml
<PackageReference Include="HEAL.HeuristicLib" Version="VERSION" />
<PackageReference Include="HEAL.HeuristicLib.Analyzers" Version="VERSION" PrivateAssets="all" />
```

The package is a development dependency. `PrivateAssets="all"` keeps its tools in your project, so they do not flow to projects or packages that depend on it. The core package works without it, including catalogs and documents.

The tools need Roslyn 5.9 or later, as shipped with the .NET SDK 10.0.400. An older compiler skips them and reports warning `CS9057`. Code using `[Parameter]` then fails to compile with `CS0616`, because the generator supplies the attribute itself.

## Next steps

- [Write an operator](/extend/writing-operators) or [an algorithm](/extend/writing-algorithms) that uses its parameters.
- [Authoring discoverable configurations](/extend/configuration) makes your component available to catalogs and documents.
