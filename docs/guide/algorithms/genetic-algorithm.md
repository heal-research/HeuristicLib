# Genetic algorithm

Use a population when good candidates contain pieces worth combining (Holland, 1975). Two delivery routes might each have a short stretch of road that the other lacks. A permutation crossover can reuse order from both parents while keeping every stop exactly once.

## Follow one generation

<GaGeneration>

For a population of 50, selection supplies 100 parent slots for 50 children. A good route can fill more than one slot. Mutation gets another chance to change each child before evaluation.

</GaGeneration>

The selector influences which routes become parents. Crossover decides what their children inherit. The replacer keeps the configured number of elites from the old population, as in the elitist model of De Jong (1975). With the [default single elite](/reference/algorithms#geneticalgorithmdefaults), a successful route can survive even if every child is worse.

`Elites` takes a count or a share. The integer `3` keeps three candidates. The real number `0.05` keeps five percent of `PopulationSize`, rounded up, so it always keeps at least one. A share stays the same when you [vary the population size in a grid](../execution/experiments#explore-a-parameter-grid). `1` keeps one candidate, while `1.0` keeps the whole population and leaves no places for children.

## Separate two mutation decisions

For a **real vector** with ten coordinates, suppose `MutationRate` and the Gaussian mutator’s `positions` are both 0.2. Of 50 children, expect about ten to reach the mutator. Each selected child has two coordinates chosen on average. Individual children can have none.

[Compare a fixed count with a probability](../fundamentals/operators#choose-the-positions-an-operator-changes) inside the mutator.

## Diagnose slow progress

If many children are identical, inspect the parents and mutation settings. If a run produces promising children that rarely improve on their own parents, try [offspring selection](./offspring-selection) and count its extra evaluations.

[Configure the real-vector example](../fundamentals/algorithms#configure-a-genetic-algorithm) or [solve a routing problem](/examples/traveling-salesperson).

## References

- De Jong, K. A. (1975). An analysis of the behavior of a class of genetic adaptive systems. PhD thesis, University of Michigan.
- Holland, J. H. (1975). Adaptation in natural and artificial systems: An introductory analysis with applications to biology, control, and artificial intelligence. University of Michigan Press.
