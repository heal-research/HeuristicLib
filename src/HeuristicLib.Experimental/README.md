# HeuristicLib.Experimental

Use this extension to [HeuristicLib](https://www.nuget.org/packages/HEAL.HeuristicLib) to study candidate ancestry, measure changes in a Pareto front or run research algorithms such as ALPS.

> [!WARNING]
> HeuristicLib is in alpha, and this package changes faster than the core library. Its APIs can change or move between prereleases. Pin the package version when repeatable builds matter.

## What it adds

- Research algorithms such as ALPS and the open ended relevant alleles preserving genetic algorithm.
- Genealogy workflows and analyzers for population level and Pareto front history, including hypervolume.
- Dynamic problems, such as moving peaks and dynamic Quadratic Assignment, and the BBOB test function suite.

This package references the core library. For a standard genetic algorithm or NSGA-II with basic quality tracking, install only `HEAL.HeuristicLib`.

## Install

```console
dotnet add package HEAL.HeuristicLib.Experimental --prerelease
```

## Documentation

For individual experimental types, read the XML documentation in your editor.

- [HeuristicLib documentation](https://heuristiclib.github.io/)
- [Evolve step sizes](https://heuristiclib.github.io/examples/self-adaptation.html)
- [Age layers](https://heuristiclib.github.io/examples/age-layers.html)
- [Tune settings](https://heuristiclib.github.io/examples/tune-settings.html)
- [Track progress toward a Pareto front](https://heuristiclib.github.io/examples/multi-objective.html#track-progress-toward-the-front)
- [Source code and issues](https://github.com/heal-research/HeuristicLib)
