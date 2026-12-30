# Constructing configurations

An editor can give feedback as the user fills in a draft. Which check to use depends on what the editor knows.

| Question                                           | Call                            | Example                                     |
| -------------------------------------------------- | ------------------------------- | ------------------------------------------- |
| Do the links resolve?                              | `document.ValidateReferences()` | A reference points to a deleted definition. |
| Can the catalog interpret the draft for this slot? | `catalog.CheckBuild(...)`       | The mutator is missing its strength.        |
| Can the components be constructed?                 | `catalog.Build(...)`            | A constructor rejects a supplied value.     |
| Can the algorithm run on this problem?             | `algorithm.Validate(...)`       | The population size must be positive.       |

`Build` checks the document and a run validates the graph by default. Call the checks separately when you want to show diagnostics before taking the next step.

The examples build a genetic algorithm for `IAlgorithm<RealVector>` that mutates one position with Gaussian noise of strength 0.1, for the four-dimensional Sphere problem.

::: details Namespaces for the examples
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#imports{csharp}
:::

## Check and build

This document names every required child. It writes the mutator inline:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#construction-document{csharp}

Check it for the root slot, then build it:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#construction-build{csharp}

`CheckBuild` returns a `ValidationReport`. It checks the document version, the references, the [nesting depth](/reference/configuration-format#nesting-depth) and the [size](/reference/configuration-format#size-and-report-length) first. Then it checks that each definition names a catalog entry that fits its slot, that each required key is present, that each setting has a value of the right kind and that each named definition fits all its uses. It decodes settings with the catalog's converters but calls no constructor.

`Build` runs the same check and then constructs the graph. Here it returns a `GeneticAlgorithm<RealVector>` with the Gaussian mutator, a population of 50 and a limit of 20 generations. Omitted optional settings take their C# defaults, such as a mutation rate of 0.1 and a tournament selector. All references to one definition become one instance.

The root slot drives type inference. `IAlgorithm<RealVector>` fixes the candidate type, and the children fix the rest. A wrapper whose child algorithm produces a population state takes that search state from the child. A named definition takes its type arguments from a typed use elsewhere in the document.

## Read the report

`CheckBuild` can report several problems in one pass. Within each definition it reports unknown settings in ordinal order by name. Try removing the crossover and misspelling the mutation strength.

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#construction-defects{csharp}

```text
root.Crossover: missing required setting.
root.Mutator.Strength: unknown setting on 'RealVector.GaussianMutator'.
root.Mutator.MutationStrength: missing required setting.
```

A path starts at `root` for the root definition and at `definitions` for a named definition, such as `definitions["mutation"].MutationStrength`. Each diagnostic also has a stable `Code`, such as `missing-input` for the crossover, and a `Location` whose segments lead to the input. An editor can use both to mark the input and offer a correction. [Diagnostics](/reference/configuration-format#diagnostics) lists the codes and the forms of a location.

`Build` throws an `InvalidOperationException` with the same diagnostics. Show the report to the user before you build.

## What the check cannot see

`CheckBuild` runs no constructors or property initializers, so some failures appear only in `Build`:

- A constructor can reject a combination of values. The exception names the configuration and includes the constructor's own message.
- A property setter can reject an individual setting. The exception names that setting within the configuration.
- A property initializer can supply a child that the catalog excludes, such as the default tournament selector in [a restricted catalog](./catalogs#keep-the-defaults-in-the-catalog).

Reading the static parameter declarations can run type initializers. Use catalogs of trusted assemblies only.

## Validate against the problem

The catalog knows nothing about the problem. Validate the built algorithm before the run:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#construction-run{csharp}

`IAlgorithm<RealVector>` holds any real-vector algorithm but names no search state. A run needs that state, so the host casts to the form it can consume. `Validate` checks the settings of every configuration in the graph, the invariants that each operator declares against the search space and whether each configuration was written for this execution. A run performs the same validation unless you pass `validate: false`.

A document can build and still fail validation. A population of zero passes the catalog check, because zero is an integer:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#construction-validation{csharp}

```text
PopulationSize: must be positive, but is 0
```

This root slot names the search state, so the result can be validated and run without a cast. Validation paths are relative to the validated configuration and have no `root.` prefix.

To check only whether a graph fits an execution, without a problem instance, call `SearchConfigurationValidation.Validate(algorithm, execution)`.

## Select the root type at runtime

A host that chooses the root contract at runtime passes it as a `Type`:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#construction-runtime-root{csharp}

The type must be a closed configuration class or interface. Keep this choice in the host, so clients only send catalog identifiers.

## Next step

[Save the configuration](./persistence) as JSON and load it in another process.
