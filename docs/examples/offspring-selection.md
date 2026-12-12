# Offspring selection

How hard is it to improve on the current population? An offspring selection genetic algorithm (OSGA) tests each offspring against its own parents. It keeps trying until enough offspring succeed or the pressure limit takes effect.

[Test a single child against its parents](/guide/algorithms/offspring-selection) before measuring the cost of a full generation.

## Configure and run

Start with a [console project](/guide/getting-started#create-the-project) and replace `Program.cs` with these two blocks. The built-in traveling salesperson problem has a single objective, the tour length.

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Examples/OffspringSelectionDocumentationSpecs.cs#osga-imports{csharp}

Use the same operators you would give a `GeneticAlgorithm`. Trace the attempts and divide each count by the population size to get **selection pressure**. Skip generation zero because it contains the initial population.

<<< ../../test/HeuristicLib.Tests.Docs/Examples/OffspringSelectionDocumentationSpecs.cs#osga-ordinary{csharp}

</ExampleFile>

### Read the pressure trace

<script setup>
import SelectionThreshold from "../.vitepress/theme/figures/SelectionThreshold.vue";
import PressureBars from "../.vitepress/theme/figures/PressureBars.vue";
</script>

<PressureBars>

The first generation takes 149 attempts to fill 30 places. In generation 3 the algorithm reaches the limit of 300 attempts, accepts the next nine offspring to fill the population and stops. That gives a final pressure of 309 ÷ 30 = 10.3.

</PressureBars>

The configured 20 generations are an upper bound. The [pressure limit](#when-the-run-ends) ends this run much earlier.

## How a generation is filled

Each generation repeats these steps in batches of `OffspringBatchSize`:

1. Select two parents for each offspring, cross them, mutate at the `MutationRate` and apply the optional refiner.
2. Evaluate the batch. Every offspring is evaluated once.
3. Compare each offspring with its own parents. It succeeds when it is strictly better than the [threshold between them](#set-the-comparison-factor).

The generation is complete when the population is full. `SuccessRatio` sets the share of places that only successful offspring can take. The remaining places go to the first unsuccessful offspring, as in HeuristicLab. The original papers choose them at random from all unsuccessful offspring instead. With the default of 1, every place needs a success.

The best `Elites` of the previous population then replace the worst offspring. Copying an elite costs no extra evaluation. If a [reevaluation trigger](/guide/fundamentals/algorithms#reevaluation) fires, the algorithm refreshes the parent scores once before selection and uses them across all batches in that generation.

With `CompareBeforeMutation`, the comparison judges the offspring right after crossover. The refiner and evaluator run before the comparison, and again for every offspring that is mutated afterwards. The population receives the mutated offspring, but whether it succeeded was decided before mutation. This costs one more refinement and evaluation per mutated offspring.

A batch is always evaluated completely, even if the population fills up partway through it. The remaining offspring, at most one fewer than a batch, are discarded and not counted as attempts. A smaller `OffspringBatchSize` evaluates fewer offspring in vain but calls every operator more often.

## When the run ends

The selection pressure of a generation is its number of attempts per population member. A generation that reaches `MaximumSelectionPressure` fills its remaining places with the next offspring, successful or not, and the run ends after it. With a population of 30 and a maximum of 10, every offspring after the 300th is accepted. Filling the population adds at most one offspring per member, so the final pressure can exceed the maximum by a little more than one. Set `MaximumSelectionPressure` to `null` to disable the pressure cap. With no cap, a generation can continue indefinitely if too few offspring succeed. `MaximumGenerations` and a `Terminator` end the run as in a genetic algorithm.

Each state reports its generation:

| Property                        | Meaning                                                   |
| ------------------------------- | --------------------------------------------------------- |
| `Generation`                    | Generations since the initial population, which has zero  |
| `ComparisonFactor`              | The factor the offspring were compared with               |
| `AttemptedOffspring`            | Offspring compared until the population was full          |
| `SuccessfulOffspring`           | Attempted offspring that succeeded                        |
| `SelectionPressure`             | Attempted offspring per population member                 |
| `SuccessRatio`                  | Successful offspring per population member                |
| `SelectionPressureLimitReached` | Whether the generation reached `MaximumSelectionPressure` |

## Set the comparison factor

The comparison factor places the threshold between the parents. At 1, the default, an offspring must beat the better parent. At 0, beating the worse parent is enough. At 0.5, the threshold is halfway between their objective values.

<SelectionThreshold>

Minimize a score with parent values 2 and 10. The shaded interval shows scores between the parents that beat the threshold. At a factor of 0.5 the offspring ties the threshold of 6. A tie fails the strict improvement test.

</SelectionThreshold>

A `NaN` objective value counts as infinitely bad, so an offspring that has it never succeeds. An offspring with a finite value beats an infinitely bad parent. If only one parent is infinitely bad, a factor of 1 still compares with the other one, and any lower factor accepts every finite value.

A number sets a fixed factor. The original paper raises the factor from 0 to 1 during the run, so that the search starts broad and becomes more directed. A `LinearComparisonFactor` raises or lowers it in equal steps:

<<< ../../test/HeuristicLib.Tests.Docs/Examples/OffspringSelectionDocumentationSpecs.cs#osga-factors{csharp}

A linear factor uses `MaximumGenerations` minus one as its schedule length because the initial population occupies one slot. Set `Generations` on the factor to give it its own schedule length. The ramp reaches its end value in the last scheduled offspring generation if the run gets that far. When the start and end values differ, validation requires either `Generations` or `MaximumGenerations`. A run that starts from an earlier OSGA state continues the schedule at that state's generation.

For another schedule, derive a record from `ComparisonFactor` and implement `GetValue`. Override `RequiresGenerationLimit` if the schedule needs the configured limit on offspring generations.

## Observe and limit the work

Your own operators work as they do in every other algorithm. This mutator swaps two positions of a tour:

<<< ../../test/HeuristicLib.Tests.Docs/Examples/OffspringSelectionDocumentationSpecs.cs#osga-swap{csharp}

Selection, crossover, refinement and evaluation run once per batch. Mutation runs only for batches that have offspring to mutate, and with `CompareBeforeMutation`, refinement and evaluation run a second time for those. Counters, timers and traces see every call:

<<< ../../test/HeuristicLib.Tests.Docs/Examples/OffspringSelectionDocumentationSpecs.cs#osga-external{csharp}

Budgets take effect between generations. A generation that has started runs to its end, so a run can exceed an evaluation budget by up to one generation's evaluations. These include the unused offspring of the last batch and, with `CompareBeforeMutation`, the second evaluation of mutated offspring.

[Canceling a run](/guide/execution/running-algorithms#cancel) also takes effect before each batch, so it ends a generation that never fills its population. The unfinished generation is discarded.

## Differences from HeuristicLab

The algorithm follows [HeuristicLab's OSGA](https://github.com/heal-research/HeuristicLab/blob/c57538bf4bf4e944e75bcac0468c33ec5a27d4bf/HeuristicLab.Algorithms.OffspringSelectionGeneticAlgorithm/3.3/OffspringSelectionGeneticAlgorithmMainOperator.cs) with these differences:

- The default comparison factor is fixed at 1. HeuristicLab's rises from 0 towards 1 over the run.
- A `LinearComparisonFactor` reaches its end value at the end of its schedule. HeuristicLab's rising factor stops one step short of it.
- An offspring with a finite objective value beats an infinitely bad parent. In HeuristicLab, offspring of a parent with a `NaN` or infinite value never succeed.
- Evaluating elites again and filling the population with parents are not available.

## Reference

Affenzeller, M. and Wagner, S. (2005). [Offspring Selection: A New Self-Adaptive Selection Scheme for Genetic Algorithms](https://doi.org/10.1007/3-211-27389-1_52). Adaptive and Natural Computing Algorithms, Springer, 218–221.
