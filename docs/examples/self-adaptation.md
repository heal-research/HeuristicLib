# Evolve mutation step sizes

Each candidate carries mutation step sizes that evolve alongside its coordinates (Schwefel, 1981; Beyer and Schwefel, 2002).

::: warning Experimental
Self-adaptation is in the Experimental package, whose API may change between prereleases. In a [.NET 10 console project](/guide/getting-started#create-the-project), install it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-imports{csharp}

```csharp
var cancellationToken = CancellationToken.None;
```

The last variable is 1,000 times more sensitive than the first.

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-problem{csharp}

## Use the self-adaptive evolution strategy

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-evolution-strategy{csharp}

The run reaches 1 in every coordinate. The problem scores the point (object parameters). Mutation also changes step sizes (strategy parameters). Set `stepSizePerPosition: false` to share one step size across similarly scaled variables.

Start within the width of the bounds. Oversized steps can trap candidates at the corners.

## Add self-adaptation to any algorithm

A genetic algorithm can use the same operators and decoder.

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/SelfAdaptationDocumentationSpecs.cs#self-adaptation-genetic-algorithm{csharp}

```csharp
Console.WriteLine($"Point: {string.Join(", ", point)}");
Console.WriteLine($"Step sizes: {string.Join(", ", evolvedStepSizes)}");
var result = await geneticAlgorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
Console.WriteLine($"Genetic algorithm score: {result.Population.EvaluatedCandidates.Min(x => x.ObjectiveVector[0])}");
```

</ExampleFile>

- The algorithm searches candidates made of two parts, the point and its step sizes. `On` places an operator on one part, and the creator and the crossover combine one for each.
- `LogNormalSelfAdaptiveMutator` mutates the step sizes first, then the point with the new step sizes.
- `Decoded(stepSizes)` turns the algorithm into one for the original problem, which sees only the point. [Decoders](/reference/candidate-model#searching-another-representation) explain how.

Selection must favor useful step sizes. This example mutates every child and uses tournaments of seven. With tournaments of two it fails to solve the problem.

For a [composite candidate](/reference/candidate-model#strategy-parameters-and-self-adaptation), select a part with `StepSizeSelfAdaptation.For(component)`. Apply `new LogNormalSelfAdaptiveMutator().On(stepSizes.Adapted).KeepOthers()` to preserve other parts.

To mutate an order too, combine both slots with `CompositeMutator.Create(...).KeepOthers()`. Use `new SwapMutator().AppliedAtRate(0.5).On(stepSizes.ObjectParameters.Then(orderComponent))` so some children retain a good order while step sizes evolve. For a single strength controlled by run feedback, see [adaptable parameters](/guide/fundamentals/operator-composition#adaptable-parameters).

## References

- Beyer, H.-G. and Schwefel, H.-P. (2002). [Evolution strategies: A comprehensive introduction](https://doi.org/10.1023/A:1015059928466). Natural Computing 1(1), 3–52.
- Schwefel, H.-P. (1981). Numerical optimization of computer models. Wiley.
