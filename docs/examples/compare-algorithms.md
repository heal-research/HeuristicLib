# Compare algorithms

How much quality do you gain by maintaining a population? Compare a genetic algorithm with a hill climber across twenty seeds. Both get a budget of 20,000 evaluations on each of two ten-dimensional functions. Sphere (De Jong, 1975) has one minimum. Rastrigin (Rastrigin, 1974; Mühlenbein et al., 1991) has many local minima near integer coordinates.

## Create the project

```console
dotnet new console --framework net10.0 --name CompareAlgorithms
cd CompareAlgorithms
dotnet add package HEAL.HeuristicLib --prerelease
```

Replace `Program.cs` with the complete file or copy both blocks in order.

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Examples/CompareAlgorithmsDocumentationSpecs.cs#compare-algorithms-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Examples/CompareAlgorithmsDocumentationSpecs.cs#compare-algorithms-program{csharp}

</ExampleFile>

Run it with `dotnet run`. It prints the best, median and worst result of the twenty runs and the average number of evaluated candidates:

```text
configuration                best     median      worst  evaluations
Sphere, GA                6.41E-06   1.97E-05   6.91E-05        20098
Sphere, hill climber        0.0122     0.0298     0.0514         4421
Rastrigin, GA                0.996       2.49       4.98        20098
Rastrigin, hill climber       42.1        103        167          751
```

<script setup>
import TrialComparison from "../.vitepress/theme/figures/TrialComparison.vue";
</script>

<TrialComparison>

Switch between objective values and evaluations. The hill climber leaves much of its budget unused, especially on Rastrigin. The genetic algorithm (GA) uses its full allowance on both functions.

</TrialComparison>

## Give every algorithm the same budget

A generation of a genetic algorithm and a step of a hill climber do different amounts of work, so the example limits evaluations, not iterations. `LimitedToCandidates(evaluator, budget)` stops an algorithm once its evaluator has processed `budget` candidates. The genetic algorithm sets `maximumGenerations: null`, so the budget alone stops it. The hill climber can stop earlier if none of its neighbors improves the current solution.

The budget is checked after each state, so a run can finish the batch that crosses it. `Last(point => point.Evaluations <= budget)` therefore selects the last recorded improvement at or below the common limit, even when a run ends early. `Analyzer.BestSoFar<RealVector>()` records the best objective over all evaluated candidates of a run, so the comparison does not depend on what each algorithm keeps in its final state.

`Repeat(20)` with seed `999` runs each configuration twenty times on the same random streams. The evaluations column shows how much of the budget each configuration actually used.

## Read the result

On Sphere both algorithms find the minimum region. The hill climber samples [one batch of 100 neighbors](/guide/fundamentals/algorithms#how-a-hill-climber-chooses-a-neighbor) per step and moves to the best one if it improves. With a fixed mutation strength of `0.1`, improving neighbors become rare close to the minimum: after about 4,420 evaluations on average a whole batch fails to improve and the run ends. Its median objective is about three orders of magnitude larger than the genetic algorithm’s.

On Rastrigin the difference is the point of the example. The hill climber stops after about 750 evaluations in the first local minimum it reaches, with a median of `103`, and leaves the rest of its budget unused. The genetic algorithm keeps a population that can cross between minima. Its median is `2.49`, halfway between local minima with two and with three coordinates one unit away from the optimum. Its best run ends at `0.996`, in a local minimum with one such coordinate.

A baseline such as the hill climber shows whether a population is worth its cost. Here it clearly is on Rastrigin. The spread within one configuration matters too: on Rastrigin the genetic algorithm ends anywhere between `0.996` and `4.98`, which is why each configuration runs twenty times.

## Next steps

- Follow the [hill climber’s choice of neighbor](/guide/algorithms/hill-climber) and the [genetic algorithm’s choice of parents](/guide/algorithms/genetic-algorithm).
- [Algorithms](/guide/fundamentals/algorithms#compare-algorithms-fairly) lists the rules of a fair comparison.
- [Experiments](/guide/execution/experiments) varies the settings of one algorithm over a parameter grid.
- [Analysis of algorithm runs](/guide/execution/observability-and-analysis) reads runs at other clocks, such as elapsed time.

## References

- De Jong, K. A. (1975). An analysis of the behavior of a class of genetic adaptive systems. PhD thesis, University of Michigan.
- Mühlenbein, H., Schomisch, M. and Born, J. (1991). [The parallel genetic algorithm as function optimizer](<https://doi.org/10.1016/S0167-8191(05)80052-3>). Parallel Computing 17(6–7), 619–632.
- Rastrigin, L. A. (1974). Sistemy ekstremal'nogo upravleniya [Systems of extremal control]. Nauka.
