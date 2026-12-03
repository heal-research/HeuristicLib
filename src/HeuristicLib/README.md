# HeuristicLib

Heuristic and evolutionary optimization for modern .NET.

HeuristicLib is a .NET library for building, running and studying heuristic optimization algorithms. Configure a genetic algorithm, hill climber, evolution strategy or NSGA-II in plain C#. Combine typed operators with your problem, stream every search state and repeat runs with deterministic random seeds.

The library is developed by the [Heuristic and Evolutionary Algorithms Laboratory](https://heal.heuristiclab.com/), the research group behind [HeuristicLab](https://github.com/heal-research/HeuristicLab) and [Operon](https://github.com/heal-research/operon).

> [!WARNING]
> HeuristicLib is in alpha. Public APIs can change while the design settles. Pin the package version when repeatable builds matter.

## Features

- Configure algorithms with C# object initializers and records.
- Keep candidate types connected through the whole algorithm. Run validation checks search space, problem and operator compatibility.
- Stream search states or attach analyzers for quality, diversity, genealogy and evaluation counts.
- Reproduce a run from its root seed. Forked random streams keep parallel work independent of scheduling.
- Repeat configurations, build typed parameter grids and process independent trials concurrently.
- Use built in real, integer, Boolean, permutation and symbolic expression representations.

## Install

HeuristicLib targets .NET 10.

```console
dotnet add package HEAL.HeuristicLib --prerelease
```

## Example

This program minimizes the Rastrigin benchmark function with a genetic algorithm:

```csharp
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;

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
    RandomNumberGenerator.Create(seed: 123));

var best = finalState.Population.EvaluatedCandidates
    .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.TotalOrderComparer)!;

Console.WriteLine($"Best objective: {best.ObjectiveVector[0]:F8}");
```

[Build your first optimizer](https://heuristiclib.github.io/guide/getting-started.html) explains each part of this program.

## Related packages

- [HEAL.HeuristicLib.Experimental](https://www.nuget.org/packages/HEAL.HeuristicLib.Experimental): research algorithms, genealogy workflows and additional analyzers.
- [HEAL.HeuristicLib.PythonInterop](https://www.nuget.org/packages/HEAL.HeuristicLib.PythonInterop): helpers for hosting HeuristicLib from Python.

## Documentation

- [Build your first optimizer](https://heuristiclib.github.io/guide/getting-started.html)
- [Understand the core concepts](https://heuristiclib.github.io/guide/)
- [Choose an algorithm](https://heuristiclib.github.io/guide/fundamentals/algorithms.html)
- [Run repeatable experiments](https://heuristiclib.github.io/guide/execution/experiments.html)
- [Browse examples](https://heuristiclib.github.io/examples/)
- [Source code and issues](https://github.com/heal-research/HeuristicLib)
