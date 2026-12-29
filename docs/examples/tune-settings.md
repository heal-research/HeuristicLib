# Tune algorithm settings

When a grid would be too large, let a second algorithm search ranges of settings. Grefenstette (1986) tuned a genetic algorithm this way with another genetic algorithm.

::: warning Experimental
`Tunable` is in the Experimental package, whose API may change between prereleases. In a [.NET 10 console project](/guide/getting-started#create-the-project), install it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-imports{csharp}

```csharp
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

var cancellationToken = CancellationToken.None;
var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
var algorithm = GeneticAlgorithm.Create(
    new RealCreator(),
    new UniformArithmeticCrossover { Alpha = 0.7 },
    new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
    populationSize: 100,
    maximumGenerations: 100,
    mutationRate: 0.2);

static double BestOf(PopulationState<RealVector> state)
{
    return state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
}
```

Use `AsTunable()` and `VaryBy` with a path or descriptor. Choose a `ParameterRange`.

- `Between` searches an interval of integers or real numbers.
- `LogBetween` searches an interval by order of magnitude, which suits settings such as a mutation strength.
- `OneOf` chooses from listed values, such as several mutators.

`AsProblem` turns the configuration into a search problem. Score each configuration by its best result. Forward the cancellation token to the inner run.

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable{csharp}

`Decode` returns the configured algorithm. The outer search combines real and integer operators for the two parts of each candidate. To reduce noise, score each candidate by the median of five runs.

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-run{csharp}

Check the winning settings on a fresh seed to guard against lucky results.

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-check{csharp}

```text
mutation rate 0.47, strength 0.53, elites 5
median before: 0.0068
median after:  0.0000
```

Even this small search costs about 200 inner runs, and it is easily misled. Only about one in five of the tuner seeds 1 to 48 finds settings that improve the median on the fresh seed.

## Tune an operator

To tune just the mutator, score it inside the algorithm using the same tuner.

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-tunable-operator{csharp}

```csharp
Console.WriteLine($"Tuned mutation strength: {tunedMutator.MutationStrength}");
```

</ExampleFile>

Scoring only the mutated candidates can favor a mutator that barely changes them.

## References

- Grefenstette, J. J. (1986). [Optimization of control parameters for genetic algorithms](https://doi.org/10.1109/TSMC.1986.289288). IEEE Transactions on Systems, Man, and Cybernetics 16(1), 122–128.
