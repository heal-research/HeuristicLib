# Search cookbook

Start with the [first optimizer project](/guide/getting-started#create-the-project). Download a recipe as `Program.cs`, replace the file in your project and run `dotnet run`. The downloads include the [shared setup](#shared-setup) for a four-dimensional Rastrigin problem. Smaller scores are better.

| I want to…                                       | Recipe                                      |
| ------------------------------------------------ | ------------------------------------------- |
| Find out when a good answer first appeared       | [Record improvements](#record-improvements) |
| Inspect progress without losing it               | [Pause and resume](#pause-and-resume)       |
| Check whether a result was lucky                 | [Repeat a search](#repeat-a-search)         |
| Try a set of population sizes and mutation rates | [Compare settings](#compare-settings)       |

## Shared setup

<div id="recipe-setup">

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-imports{csharp}

```csharp
using HEAL.HeuristicLib.Problems.TestFunctions;

var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
var algorithm = GeneticAlgorithm.Create(
    new UniformDistributedCreator(),
    new UniformArithmeticCrossover { Alpha = 0.7 },
    new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
    populationSize: 100,
    maximumGenerations: 100,
    mutationRate: 0.2);
```

</div>

## Record improvements

Attach a best-so-far analyzer when creating the run. Use the same analyzer instance to retrieve the trace.

<ExampleFile name="Program.cs" setup-id="recipe-setup" title="Record improvements (Program.cs)">

```csharp
var random = RandomNumberGenerator.Create(seed: 42);
```

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#observability-simple-best{csharp}

</ExampleFile>

Each line pairs an evaluation count with a new best score. A gap between lines means the search spent evaluations without improving the record. If the count looks too low, [check where the analyzer sits](/guide/architecture-tour).

## Pause and resume

Leave the stream after two samples. Keep both the run and its trace.

<ExampleFile name="Program.cs" setup-id="recipe-setup" title="Pause and resume (Program.cs)">

```csharp
var random = RandomNumberGenerator.Create(seed: 42);
var cancellationToken = CancellationToken.None;
```

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#run-pause{csharp}

```csharp
Console.WriteLine($"Paused after {trace.SampleCount} samples");
```

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ObservabilityDocumentationSpecs.cs#run-resume{csharp}

```csharp
Console.WriteLine($"Finished with {trace.SampleCount} samples and {final.Population.EvaluatedCandidates.Count} candidates");
```

</ExampleFile>

The sample count grows from 2 to 100 because the same trace receives later samples. Creating another run would start a separate history. For a request from another task, see [external pause controls](/guide/execution/running-algorithms#pause).

## Repeat a search

Run 20 trials with one root seed. Extract the best member of each final population and sort the scores.

<ExampleFile name="Program.cs" setup-id="recipe-setup" title="Repeat a search (Program.cs)">

```csharp
var cancellationToken = CancellationToken.None;
```

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-repeat{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-summary{csharp}

</ExampleFile>

In the [documented run](/guide/execution/experiments#repeat-a-configuration), 11 of 20 trials finish below 0.01. Reporting that frequency tells a reader how often the search reaches the target.

## Compare settings

Cross three population sizes with two mutation rates. Derive the number of elites from the population size, then run each combination five times.

<ExampleFile name="Program.cs" setup-id="recipe-setup" title="Compare settings (Program.cs)">

```csharp
var cancellationToken = CancellationToken.None;
```

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-grid{csharp}

Use the problem’s ordering to pick a winner from each final population before grouping the results.

```csharp
double BestOf(PopulationState<RealVector> state)
{
    var best = state.Population.EvaluatedCandidates
        .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;
    return best.ObjectiveVector[0];
}
```

<<< ../../test/HeuristicLib.Tests.Docs/Execution/ExperimentDocumentationSpecs.cs#experiment-grid-summary{csharp}

</ExampleFile>

Expect six groups and 30 trials. A population of 200 does more work per generation than a population of 50. Use this grid to [explore the tradeoff](/guide/execution/experiments#grid-results). For a comparison at equal cost, [limit evaluations](/examples/compare-algorithms#give-every-algorithm-the-same-budget).
