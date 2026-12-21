# Build your first optimizer

Build a console app that searches for four numbers. The Rastrigin function (Rastrigin, 1974; Mühlenbein et al., 1991) scores each candidate vector. The closer the score gets to zero, the better.

Start with the [complete program](#create-the-project), then [stream its generations](#watch-the-search-progress) and [record every improvement](#record-a-quality-curve). The homepage replay shows a two-dimensional version so you can see both coordinates at once.

::: warning Prerelease package
HeuristicLib is under active development. Pin the package version in applications where repeatable builds matter.
:::

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A terminal and editor

## Create the project

```console
dotnet new console --framework net10.0 --name FirstOptimizer
cd FirstOptimizer
dotnet add package HEAL.HeuristicLib --prerelease
```

Download `Program.cs` into the project or replace its contents with both blocks below.

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/GettingStarted/GettingStartedDocumentationSpecs.cs#getting-started-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/GettingStarted/GettingStartedDocumentationSpecs.cs#getting-started-program{csharp}

</ExampleFile>

Run it:

```console
dotnet run
```

```
Best objective: 0.00000013
Candidate: 0.000020, 0.000010, 0.000000, -0.000013
```

## Read the result

The output on this page uses the invariant culture. Under another culture, numbers print with that culture's decimal separator.

The run found a candidate with an objective value of about `0.00000013`, close to the known minimum of `0` at the zero vector.

Use `RunToCompletionAsync` for a final answer, `RunStreaming` for progress or an [explicit run](/guide/execution/running-algorithms#explicit-runs-for-control-and-analysis) for analysis and pause controls.

Seed `1` gives this result. Other seeds can settle near local minima such as `0.995` or `1.99`, especially with fewer candidates or generations.

## Optimizer components {#what-the-program-assembled}

| Part                    | Role in this example                                                                            |
| ----------------------- | ----------------------------------------------------------------------------------------------- |
| `TestFunctionProblem`   | Evaluates each vector with the Rastrigin function                                               |
| Search space            | Supplied by the problem: a `BoundedRealVectorSearchSpace` with the dimension and valid bounds   |
| `GeneticAlgorithm`      | Controls the population and generation loop                                                     |
| Creator                 | Produces the initial candidate vectors inside the run's search space                            |
| Crossover and mutator   | Produce variation from selected candidates                                                      |
| Selector                | Chooses candidates that can reproduce. Omitted here, so the default tournament selector is used |
| Random number generator | Makes the stochastic decisions reproducible                                                     |

`GeneticAlgorithm.Create` infers the candidate type from the operators. The run checks compatibility with the problem and search space.

### The mutation rate and the mutated positions

`MutationRate = 0.2` sends roughly one child in five to the mutator. Within those children, `positions: 0.2` gives each coordinate a 20% chance of changing. Use `positions: 1` to select exactly one coordinate.

[Follow one generation](./algorithms/genetic-algorithm) to see how selection, crossover and mutation fit together.

## Search progress {#watch-the-search-progress}

`RunToCompletionAsync` returns only the final state. Use `RunStreaming` when you want progress from every generation:

<<< ../../test/HeuristicLib.Tests.Docs/GettingStarted/GettingStartedDocumentationSpecs.cs#getting-started-streaming{csharp}

```
Generation 100: 0.00049811
Generation 200: 0.00002272
Generation 300: 0.00000262
Generation 400: 0.00000050
Generation 500: 0.00000013
```

The stream starts a fresh run with seed `1` and prints every hundredth generation. Remove the `if` to see all 500.

<script setup>
import convergence from "../.vitepress/figures/getting-started-convergence";
</script>

<LineChart v-bind="convergence">

Each grid line represents a factor of 100. Mutation keeps exploring even as the best score approaches zero.

</LineChart>

## Quality curves {#record-a-quality-curve}

To keep a quality curve, add `using HEAL.HeuristicLib.Analysis;` to `Program.cs` and append this code.

<<< ../../test/HeuristicLib.Tests.Docs/GettingStarted/GettingStartedDocumentationSpecs.cs#getting-started-best-so-far{csharp}

```
Improvements: 76
Best within   1000 evaluations: 6.30305031
Best within  10000 evaluations: 0.00383421
Best within  50000 evaluations: 0.00001091
Best reached at 97200 evaluations: 0.00000013
```

`Analyzer.BestSoFar<RealVector>()` records each improvement and the evaluation count. Read the curve with `run.Result(bestSoFar)`. Here the last improvement came after 97,200 evaluations.

Compare runs at equal evaluation counts. The curve includes discarded offspring, so its best score can beat the best surviving candidate.

[Analysis of algorithm runs](/guide/execution/observability-and-analysis) covers other analyzers, clocks such as elapsed time, and observations of individual operators.

## Use your own objective

For a simple function, create a problem without defining a new class:

<<< ../../test/HeuristicLib.Tests.Docs/GettingStarted/OwnObjectiveDocumentationSpecs.cs#getting-started-own-objective-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/GettingStarted/OwnObjectiveDocumentationSpecs.cs#getting-started-own-objective{csharp}

You can pass `sphereProblem` to a compatible algorithm just like the built-in benchmark problem.

## Next steps

- [Change the problem](./using) and see what makes a workshop schedule feasible.
- [Download a cookbook recipe](/examples/cookbook) to pause the search, record improvements or compare settings in this project.
- [Follow a score](./architecture-tour) to see what the search measures when it reuses a result.

## References

- Mühlenbein, H., Schomisch, M. and Born, J. (1991). [The parallel genetic algorithm as function optimizer](<https://doi.org/10.1016/S0167-8191(05)80052-3>). Parallel Computing 17(6–7), 619–632.
- Rastrigin, L. A. (1974). Sistemy ekstremal'nogo upravleniya [Systems of extremal control]. Nauka.
