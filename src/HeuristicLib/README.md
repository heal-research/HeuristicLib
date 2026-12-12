# HeuristicLib

Build heuristic and evolutionary searches in C# on .NET 10. Use a built-in algorithm, change individual operators and measure the result across repeatable trials.

[First optimizer](https://heuristiclib.github.io/guide/getting-started.html) · [Visual guide](https://heuristiclib.github.io/guide/) · [Complete examples](https://heuristiclib.github.io/examples/)

> [!WARNING]
> HeuristicLib is in alpha. Public APIs can change while the design settles. Pin the package version when repeatable builds matter.

## Install

HeuristicLib targets .NET 10.

```console
dotnet add package HEAL.HeuristicLib --prerelease
```

## Example

This program minimizes the Rastrigin benchmark function with a genetic algorithm:

```csharp
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));

var algorithm = GeneticAlgorithm.Create(
    new UniformDistributedCreator(),
    new UniformArithmeticCrossover { Alpha = 0.7 },
    new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
    populationSize: 200,
    maximumGenerations: 500,
    mutationRate: 0.2);

var finalState = await algorithm.RunToCompletionAsync(
    problem,
    RandomNumberGenerator.Create(seed: 1));

var best = finalState.Population.EvaluatedCandidates
    .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;

Console.WriteLine($"Best objective: {best.ObjectiveVector[0]:F8}");
Console.WriteLine($"Candidate: {string.Join(", ", best.Candidate.Select(x => x.ToString("F6")))}");
```

With seed `1`, the best objective is `0.00000013`. The known minimum is zero. [Stream the generations and record improvements](https://heuristiclib.github.io/guide/getting-started.html#watch-the-search-progress) to see how the search got there.

## Explore a run

- [Configure an algorithm](https://heuristiclib.github.io/guide/fundamentals/algorithms.html) with operators for real, integer, Boolean or permutation vectors, or symbolic expression trees.
- [Inspect an evaluation](https://heuristiclib.github.io/guide/execution/observability-and-analysis.html#follow-one-evaluation) to see how an analyzer records the best objective so far.
- [Compare configurations](https://heuristiclib.github.io/guide/execution/experiments.html) with parameter grids and independent trials.

## Related packages

- [HEAL.HeuristicLib.Experimental](https://www.nuget.org/packages/HEAL.HeuristicLib.Experimental): research algorithms, genealogy workflows and additional analyzers.
- [HEAL.HeuristicLib.PythonInterop](https://www.nuget.org/packages/HEAL.HeuristicLib.PythonInterop): helpers for hosting HeuristicLib from Python.

## Documentation

- [Build your first optimizer](https://heuristiclib.github.io/guide/getting-started.html)
- [Understand the core concepts](https://heuristiclib.github.io/guide/)
- [Choose an algorithm](https://heuristiclib.github.io/guide/fundamentals/algorithms.html)
- [Explore CMA-ES for coupled variables](https://heuristiclib.github.io/guide/fundamentals/algorithms.html#cma-es)
- [Refresh scores when the problem changes](https://heuristiclib.github.io/guide/fundamentals/algorithms.html#reevaluation)
- [Stop, pause or cancel a search](https://heuristiclib.github.io/guide/execution/running-algorithms.html#stop-pause-or-cancel-a-run)
- [Run repeatable experiments](https://heuristiclib.github.io/guide/execution/experiments.html)
- [Browse examples](https://heuristiclib.github.io/examples/)
- [Source code and issues](https://github.com/heal-research/HeuristicLib)

Developed by the [Heuristic and Evolutionary Algorithms Laboratory](https://heal.heuristiclab.com/).
