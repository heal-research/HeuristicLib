# Genetic algorithm

Use a population when good candidates contain pieces worth combining. Two delivery routes might each have a short stretch of road that the other lacks. A permutation crossover can reuse order from both parents while keeping every stop exactly once.

## Follow one generation

<GaGeneration>

For a population of 50, selection supplies 100 parent slots for 50 children. A good route can fill more than one slot. Mutation gets another chance to change each child before evaluation.

</GaGeneration>

The selector influences which routes become parents. Crossover decides what their children inherit. The replacer keeps the configured number of elites from the old population. With the [default single elite](/reference/algorithms#geneticalgorithmdefaults), a successful route can survive even if every child is worse.

## Separate two mutation decisions

For a **real vector** with ten coordinates, suppose `MutationRate` and the Gaussian mutator’s `positions` are both 0.2. Of 50 children, expect about ten to reach the mutator. Each selected child has two coordinates chosen on average. Individual children can have none.

<script setup>
import PositionChoice from "../../.vitepress/theme/figures/PositionChoice.vue";
</script>

<PositionChoice>

Now look inside three selected children with six coordinates each. Compare the integer count 1 with the probability 1.0. The type of the argument changes its meaning.

</PositionChoice>

## Diagnose slow progress

If many children are identical, inspect the parents and mutation settings. If a run produces promising children that rarely improve on their own parents, try [offspring selection](./offspring-selection) and count its extra evaluations.

[Configure the real-vector example](../fundamentals/algorithms#configure-a-genetic-algorithm) or [solve a routing problem](/examples/traveling-salesperson).
