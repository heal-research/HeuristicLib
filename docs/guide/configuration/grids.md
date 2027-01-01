# Loading experiment grids

Describe an experiment in a JSON file: which settings to vary, how often to repeat each combination and which random seed to use. A program loads the file, builds every combination and runs them as an [experiment](/guide/execution/experiments).

In C#, [`VaryBy`](/guide/execution/experiments#explore-a-parameter-grid) varies the settings of an algorithm that you constructed. Use a file when the experiment comes from an editor or a script, or when you want to change it without compiling.

::: details Namespaces for the examples
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/GridGuideSpecs.cs#imports{csharp}
:::

## Write a grid

A grid is a [configuration definition](./documents) with one more field, `vary`. It maps the path of each setting to its values. This file compares three mutation rates with eight selectors:

```json
{
  "version": 1,
  "grids": [
    {
      "type": "GeneticAlgorithm",
      "parameters": {
        "Creator": { "type": "RealVector.UniformDistributedCreator" },
        "Crossover": { "type": "RealVector.DiscreteCrossover" },
        "Mutator": {
          "type": "RealVector.GaussianMutator",
          "parameters": { "Positions": 1, "MutationStrength": 0.1 }
        },
        "PopulationSize": 20,
        "MaximumGenerations": 30
      },
      "vary": {
        "MutationRate": [0.01, 0.05, 0.1],
        "Selector": [
          { "type": "TournamentSelector", "vary": { "TournamentSize": [2, 3, 4] } },
          { "type": "ProportionalSelector" },
          {
            "type": "GeneralizedRankSelector",
            "vary": { "Pressure": { "geometric": { "start": 0.1, "stop": 100, "factor": 10 } } }
          }
        ]
      }
    }
  ],
  "repetitions": 3,
  "seed": 42
}
```

A configuration in a list can have a `vary` of its own. The tournament size changes only with the tournament selector and the pressure only with the rank selector. The selectors give 3 + 1 + 4 choices, and three mutation rates make 24 parameter candidates.

`geometric` multiplies by a factor and gives 0.1, 1, 10 and 100 here. `linear` adds a step. Both must reach `stop`: `linear` exactly, and `geometric` at least after rounding.

## Build the candidates

Load the file and build it with a [catalog](./catalogs) that exposes the components it names:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/GridGuideSpecs.cs#grid-build{csharp}

`BuildGrid` returns one `ParameterCandidate` for each combination. Its `Configuration` is the algorithm, and its `Settings` list the varied paths with their values.

The order does not depend on the order of the JSON properties. The paths of a `vary` map are sorted by their characters, and the values of the last path change fastest. Lists keep their order. The candidates above start with rate 0.01 and the tournament sizes 2, 3 and 4.

## Run the experiment

The program chooses the problem and passes the repetitions, the seed and the stream setting on:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/GridGuideSpecs.cs#grid-run{csharp}

`CheckRun` validates all candidates for the problem before the first one starts. The 24 candidates run three times each, which makes 72 trials.

The index of a trial leads back to its candidate. The document of a candidate builds that one algorithm without the grid, so you can [save it](./persistence) on its own:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/GridGuideSpecs.cs#grid-best{csharp}

## Find mistakes

`CheckGrid` checks all candidates without constructing them:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/GridGuideSpecs.cs#grid-check{csharp}

Each finding names its place in the file and appears once, however many candidates it affects. If the pressure should stop at 500, the report is:

```text
grids[0].vary["Selector"][2].vary["Pressure"].geometric: does not reach 'stop'. The last value before it is 100.
```

Mistakes in a sequence or in the number of candidates are reported first. After you repair them, the check looks at the candidates. The text `"4"` in the list of tournament sizes gives:

```text
grids[0].vary["Selector"][0].vary["TournamentSize"][2]: expected an integer count or a real fraction.
```

A file can describe at most 10,000 candidates. A larger grid is reported before any candidate exists.

## Vary settings together

A `vary` list holds several maps that apply one after the other. Use it for settings that belong together, such as a population size and a number of generations that give the same number of evaluations:

```json
"vary": [
  { "PopulationSize": [20], "MaximumGenerations": [100], "MutationRate": [0.05, 0.1] },
  { "PopulationSize": [100], "MaximumGenerations": [20], "MutationRate": [0.05, 0.1] }
]
```

This gives four candidates instead of the eight that one map with all values would give.

## Reuse a configuration

`definitions` names configurations that several grids use. A grid can start from a reference to one:

```json
{
  "version": 1,
  "grids": [
    { "$ref": "ga", "vary": { "Mutator.MutationStrength": [0.05, 0.2] } },
    { "$ref": "ga", "vary": { "Mutator": [{ "type": "RealVector.PolynomialMutator" }] } }
  ],
  "definitions": {
    "ga": {
      "type": "GeneticAlgorithm",
      "parameters": {
        "Creator": { "type": "RealVector.UniformDistributedCreator" },
        "Crossover": { "type": "RealVector.DiscreteCrossover" },
        "Mutator": {
          "type": "RealVector.GaussianMutator",
          "parameters": { "Positions": 1, "MutationStrength": 0.1 }
        }
      }
    }
  }
}
```

Varying a setting inside a named definition affects only the candidate at hand, at every place where that candidate uses the definition. Other candidates keep the original.

A path leads only into configurations that the file states. To vary `Selector.TournamentSize`, add the selector to `parameters` or list it under `Selector`, because the file does not contain the default selector of the library.

## Next step

- [Experiments](/guide/execution/experiments) explains trials, random streams and how to compare results.
- [Experiment grid format](/reference/configuration-format#experiment-grids) lists every field and rule.
