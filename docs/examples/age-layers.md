# Keep a population diverse with age layers

Age-layered population structure (ALPS) gives newcomers time to improve (Hornby, 2006). Young candidates compete with one another, and the youngest layer periodically restarts.

::: warning Experimental
`AlpsGeneticAlgorithm` is in the Experimental package, whose API may change between prereleases. In a [.NET 10 console project](/guide/getting-started#create-the-project), install it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/AlpsDocumentationSpecs.cs#alps-imports{csharp}

```csharp
var cancellationToken = CancellationToken.None;
```

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/AlpsDocumentationSpecs.cs#alps-run{csharp}

Random candidates start at age zero. A child inherits its older parent's age plus one. Candidates above a layer's limit compete for a place in the next layer. Here `AgingScheme.Polynomial`, the polynomial aging scheme of Hornby (2006), with a gap of 10 gives limits of 10, 20, 40 and 90 generations, then an unlimited layer.

`Population` exposes ordinary real vectors for traces and terminators. Only the selector needs birth generations, so use a selector such as `new TournamentSelector<AgedCandidate<RealVector>>(3)`.

Inspect `Layers` from youngest to oldest, or `AgedPopulation` for all candidates. `GetAge` computes age from the birth generation.

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/AlpsDocumentationSpecs.cs#alps-layers{csharp}

```csharp
Console.WriteLine($"Best score: {best.ObjectiveVector[0]}");
```

</ExampleFile>

- `LayerSize` sets each layer's population. Five full layers here cost about 250 evaluations per generation.
- `AgeGap` is the number of generations before the bottom layer starts over. It also scales the age limits.
- `NumberOfLayers` defaults to 10. Set it to `null` to allow unlimited layers. Here the fifth opens after 90 generations.
- `Elites` protects each layer’s best members except when the youngest layer restarts. A fraction is a share of `LayerSize`, rounded up.
- `MatingPoolRange` includes younger layers in parent selection. `AgeInheritance` shifts the inherited age toward the younger parent.
- Each layer calls its operators at most once per generation. Reseeding calls only the creator, refiner and evaluator. The terminator and interceptor see the whole state once per generation.

## References

- Hornby, G. S. (2006). [ALPS: The age-layered population structure for reducing the problem of premature convergence](https://doi.org/10.1145/1143997.1144142). Proceedings of the 8th Annual Conference on Genetic and Evolutionary Computation, 815–822.
