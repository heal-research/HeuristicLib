<div align="center">

# HeuristicLib

Heuristic and evolutionary optimization for modern .NET

[![CI](https://github.com/heal-research/HeuristicLib/actions/workflows/ci.yml/badge.svg)](https://github.com/heal-research/HeuristicLib/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/HEAL.HeuristicLib.svg)](https://www.nuget.org/packages/HEAL.HeuristicLib)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4.svg)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![License: MIT](https://img.shields.io/badge/license-MIT-0b7285.svg)](https://github.com/heal-research/HeuristicLib/blob/main/LICENSE)

[Get started](https://heuristiclib.github.io/guide/getting-started.html) · [Read the guide](https://heuristiclib.github.io/guide/) · [Browse examples](https://heuristiclib.github.io/examples/) · [Report an issue](https://github.com/heal-research/HeuristicLib/issues)

</div>

Use HeuristicLib to search for a short route, fit a mathematical expression or choose among competing designs. Configure a genetic algorithm, hill climber, evolution strategy or NSGA-II in C#. Each run has its own execution state, so you can reuse the same configuration across trials.

> [!WARNING]
> HeuristicLib is in alpha. Public APIs can change while the design settles. Pin the package version when repeatable builds matter.

## Run your first search

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and create a console project.

```console
dotnet new console --framework net10.0 --name FirstOptimizer
cd FirstOptimizer
dotnet add package HEAL.HeuristicLib --prerelease
```

Replace `Program.cs` with the following code and run `dotnet run`. The genetic algorithm searches for four numbers that minimize the Rastrigin function.

```csharp
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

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

With seed `1`, the best objective is `0.00000010`. The known minimum is zero. [Stream the generations and record improvements](https://heuristiclib.github.io/guide/getting-started.html#watch-the-search-progress) to see how the search got there.

## Inside a run

[![One reusable algorithm configuration resolves to separate executors for two runs. Each run keeps its own cache and results.](docs/public/run-graphs.svg)](https://heuristiclib.github.io/guide/#configurations-and-executors)

- [Follow a score through the search](https://heuristiclib.github.io/guide/architecture-tour.html) to see why four requests can mean three evaluations.
- [Try a smaller population](https://heuristiclib.github.io/guide/#change-one-part-of-the-search) while keeping the original configuration for comparison.
- [Download a complete C# recipe](https://heuristiclib.github.io/examples/cookbook.html) to record improvements, resume a run or compare settings.

## Worked examples

| Goal                                                                                             | What you will inspect                                                    |
| ------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------ |
| [Try two route mutations](https://heuristiclib.github.io/guide/operator-playground.html)         | How swapping and reversing stops change a round trip                     |
| [Plan a tour through Berlin](https://heuristiclib.github.io/examples/traveling-salesperson.html) | The route at four generations and a curve of tour lengths                |
| [Fit an expression](https://heuristiclib.github.io/examples/symbolic-regression.html)            | An evolved tree, its predictions and its error                           |
| [Balance material use and volume](https://heuristiclib.github.io/examples/multi-objective.html)  | A Pareto front and the cheapest design that meets a capacity requirement |
| [Plan workshop production](https://heuristiclib.github.io/guide/using.html)                      | How capacity limits change the score of a production plan                |
| [Compare two algorithms](https://heuristiclib.github.io/examples/compare-algorithms.html)        | Results over twenty seeds under the same evaluation budget               |

### Interactive symbolic regression

Draw a target curve in the Python demonstrator and watch HeuristicLib evolve candidate expressions. The browser displays each generation and the final tradeoff between fit and expression complexity.

<p align="center">
  <a href="https://heuristiclib.github.io/examples/python-symbolic-regression.html#interactive-application"><img src="https://raw.githubusercontent.com/heal-research/HeuristicLib/main/docs/public/interactive-symbolic-regression.webp" alt="Interactive symbolic regression demonstrator. Open the documentation to watch it run." width="480"></a>
</p>

The complete application is in [`python-samples/PythonInteractiveDemonstrator`](https://github.com/heal-research/HeuristicLib/tree/main/python-samples/PythonInteractiveDemonstrator). It uses pythonnet to host HeuristicLib from a FastAPI application.

## What is included

| Area                      | Available components                                                                                                                       |
| ------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| Algorithms                | Genetic algorithm, offspring selection, age layers, islands, evolution strategy, CMA-ES, particle swarm, NSGA-II, G-SEMO and hill climbing |
| Candidate representations | Real, integer, Boolean and permutation vectors plus symbolic expression trees                                                              |
| Operators                 | Creation, crossover, mutation, selection, replacement, refinement and composition                                                          |
| Execution                 | Streamed states, cancellation, deterministic random streams and configurable concurrency                                                   |
| Experiments               | Repetitions, typed parameter grids, concurrent trials and analyzers                                                                        |
| Analysis                  | Quality progress, evaluation counts, duration and run observability                                                                        |
| Problems                  | Numerical test functions, traveling salesperson, quadratic assignment, knapsack and symbolic regression                                    |

Research algorithms such as the open ended relevant alleles preserving genetic algorithm are in `HEAL.HeuristicLib.Experimental`. The Experimental package also owns genealogy workflows and population level or Pareto history analyzers. Static Quadratic Assignment is part of the main package, while its dynamic variants remain Experimental. Add an explicit package reference when an example or application uses an Experimental feature:

```console
dotnet add package HEAL.HeuristicLib.Experimental --prerelease
```

## Documentation

- [Build your first optimizer](https://heuristiclib.github.io/guide/getting-started.html)
- [Understand the core concepts](https://heuristiclib.github.io/guide/)
- [Choose an algorithm](https://heuristiclib.github.io/guide/fundamentals/algorithms.html)
- [Run repeatable experiments](https://heuristiclib.github.io/guide/execution/experiments.html)
- [Train symbolic regression models](https://heuristiclib.github.io/examples/symbolic-regression.html)
- [Work with symbolic expressions](https://heuristiclib.github.io/guide/domains/symbolic-expressions.html)
- [Use HeuristicLib from Python](https://heuristiclib.github.io/guide/interop/python.html)

## Build the repository

Install the .NET SDK selected by [global.json](global.json) and run these commands from the repository root.

```console
dotnet restore
dotnet build --configuration Release --no-restore
dotnet test --solution ./HEAL.HeuristicLib.slnx --configuration Release --no-restore --max-parallel-test-modules 1
```

To preview documentation changes locally, start VitePress.

```console
npm ci
npm run docs:dev
```

Contributor rules and validation commands are in [`AGENTS.md`](https://github.com/heal-research/HeuristicLib/blob/main/AGENTS.md). Implementation and public API conventions are in the [developer guidelines](https://heuristiclib.github.io/contributing/developer-guidelines.html).

## About HEAL

<p align="center">
  <a href="https://heal.heuristiclab.com/">
    <img src="https://raw.githubusercontent.com/heal-research/HeuristicLib/main/docs/public/heal-logo.png" alt="Heuristic and Evolutionary Algorithms Laboratory" width="360">
  </a>
</p>

The library is developed by the [Heuristic and Evolutionary Algorithms Laboratory](https://heal.heuristiclab.com/), the research group behind [HeuristicLab](https://github.com/heal-research/HeuristicLab) and [Operon](https://github.com/heal-research/operon).

## License

HeuristicLib is available under the [MIT License](https://github.com/heal-research/HeuristicLib/blob/main/LICENSE).
