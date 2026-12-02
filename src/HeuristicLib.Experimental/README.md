# HeuristicLib.Experimental

Experimental algorithms, problems and analyzers for [HeuristicLib](https://www.nuget.org/packages/HEAL.HeuristicLib).

> [!WARNING]
> HeuristicLib is in alpha, and this package changes faster than the core library. Its APIs can change or move between prereleases. Pin the package version when repeatable builds matter.

## What it adds

- Research algorithms such as ALPS and the open ended relevant alleles preserving genetic algorithm.
- Genealogy workflows and analyzers for population level and Pareto front history, including hypervolume.
- Dynamic problems, such as moving peaks and dynamic Quadratic Assignment, and the BBOB test function suite.

Use this package when an application needs one of these features. Everything else is in `HEAL.HeuristicLib`, which this package references.

## Install

```console
dotnet add package HEAL.HeuristicLib.Experimental --prerelease
```

## Documentation

Experimental features have no guide pages. Their XML documentation describes them.

- [HeuristicLib documentation](https://heuristiclib.github.io/)
- [Track progress toward a Pareto front](https://heuristiclib.github.io/examples/multi-objective.html#track-progress-toward-the-front)
- [Source code and issues](https://github.com/heal-research/HeuristicLib)
