# Configure a search at runtime

Choose a genetic algorithm and its operators by name while the program runs. Check the choices, run the search and save it to a file that rebuilds the same search later.

In a C# application that already knows which components to use, [construct the records directly](/guide/configuration/#start-with-a-working-algorithm). This example models an editor or service that must discover the available components at runtime. It asks a [configuration catalog](/guide/configuration/catalogs) for choices and builds a search from their identifiers.

Use a [.NET 10 console project](/guide/getting-started#create-the-project) with the core package. Replace the generated `Program.cs` with the code blocks on this page, in order, or download the file.

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-imports{csharp}

## Discover what can search the problem

The program decides which assemblies the catalog scans. `Discover` collects the configurations in them that declare a catalog identifier. The execution signature describes the planned run: the bounded real-vector search space of the Sphere problem and the population a genetic algorithm produces.

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-discover{csharp}

```
Algorithms: AlgorithmDurationBudgetAlgorithm, CountedAlgorithm, CycleAlgorithm, EvolutionStrategy, GSEMO, GeneticAlgorithm, NSGA2, NamedAlgorithm, ObservedAlgorithm, OperatorCountBudgetAlgorithm, OperatorDurationBudgetAlgorithm, PipelineAlgorithm, SharingAlgorithm, StateTerminatedAlgorithm, TimedAlgorithm
```

All of them are conditional, because each needs choices that the program has not made yet. `EvolutionStrategy`, `GSEMO`, `GeneticAlgorithm` and `NSGA2` need their operators. The others run algorithms that are still to be chosen, `CountedAlgorithm` also needs to know what to count, and `ObservedAlgorithm` needs an observation and its receiver. [Finding compatible components](/guide/configuration/compatibility) explains the three decisions. `AlpsGeneticAlgorithm`, `CMAEvolutionStrategy`, `IslandGeneticAlgorithm`, `OffspringSelectionGeneticAlgorithm`, `ParticleSwarmOptimization` and `RandomSearch` are missing, because they produce another search state than the signature names.

## Inspect the genetic algorithm

A description lists the inputs of a catalog entry. Binding it to the requested algorithm type fixes its candidate type to `RealVector`.

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-describe{csharp}

```
Required inputs: Creator, Crossover, Mutator
```

The other inputs are optional. An omitted setting such as `PopulationSize` takes the algorithm's default. [Inspecting configurations](/guide/configuration/descriptions) covers defaults, null values and lists.

## Choose a mutator

Start a draft that names only the algorithm. The catalog can already tell which entries fit its `Mutator` slot.

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-choose{csharp}

```
Mutators:
  BestOfOperator: Conditional
  ChoosePerInvocationOperator: Conditional
  ChoosePerItemOperator: Conditional
  ConditionalOperator: Conditional
  CountedOperator: Conditional
  CreationMutator: Conditional
  CrossoverMutator: Conditional
  CycleOperator: Conditional
  ImprovementCheckingOperator: Conditional
  IteratedOperator: Conditional
  MutatedOperator: Conditional
  NamedOperator: Conditional
  NoChangeOperator: Compatible
  ObservedOperator: Conditional
  PipelineOperator: Conditional
  RealVector.BreederGeneticAlgorithmMutator: Compatible
  RealVector.GaussianMutator: Compatible
  RealVector.NonUniformMutator: Compatible
  RealVector.PolynomialMutator: Compatible
  RealVector.UniformMutator: Compatible
  RefinedOperator: Conditional
  RefinementMutator: Conditional
  RetryOperator: Conditional
  TimedOperator: Conditional
  TriggeredOperator: Conditional
```

The mutators for real vectors need a bounded search space, and the Sphere problem has one. `CountedOperator` and the other conditional entries hold operators of their own, so they stay conditional until those are chosen. This example continues with `RealVector.GaussianMutator`. Entries of other roles, such as `TournamentSelector`, are incompatible and the program skips them.

## Record the choices

Each choice becomes a definition in the draft. A definition names a catalog identifier and the inputs supplied for it. `CheckBuild` reports what is still missing and constructs nothing.

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-configure{csharp}

```
root.Mutator.Positions: missing required setting.
root.Mutator.MutationStrength: missing required setting.
```

The paths locate each gap from the root of the document. Gaussian mutation has no defaults for these two settings, so supply both. An integer `Positions` counts the positions to change, so `1` changes one coordinate of each offspring. The real number `1.0` would change all of them.

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-complete{csharp}

## Run the search

`Build` constructs the configuration graph that the draft describes. The run validates it against the problem, as it does for an algorithm written in C#.

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-run{csharp}

The Sphere function is minimized, so the best objective is the smallest one in the final population. It ends close to the optimum of zero.

## Save and reload

`Export` turns the constructed algorithm back into a document, and `ConfigurationJson` writes it as JSON. The file records every effective setting, including defaults that the draft left out, such as `PopulationSize` and the tournament `Selector`. Rebuilding it therefore does not depend on the library's defaults.

<<< ../../test/HeuristicLib.Tests.Docs/Configuration/ExampleDocumentationSpecs.cs#configuration-example-save{csharp}

</ExampleFile>

Run it with `dotnet run`. The program writes `sphere-search.json` to its working directory and prints the best objective twice. Both runs use seed 1 and the same settings, so the two values agree.

[Saving and loading configurations](/guide/configuration/persistence) explains what a file can hold and how to save an incomplete draft.

## Adapting this

The fixed identifiers stand in for a user's choices. An editor would list the entries from each query and let the user pick one.

- **Offer fewer choices.** Restrict the catalog with `Where` to the entries your application supports, as [Configuration catalogs](/guide/configuration/catalogs) shows.
- **Change the problem.** Update the execution signature with it, so that the catalog answers for the new search space.
- **Serve another program.** Let a client in Python or a browser make the choices through a host, as [Integrating external applications](/guide/interop/configuration) shows.
- **Offer your own operator.** [Expose your configuration](/extend/configuration) so that it appears in the catalog's answers.

Continue with [configuration discovery and persistence](/guide/configuration/) for the concepts behind each step.
