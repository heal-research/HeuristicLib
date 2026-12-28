# G-SEMO

The global simple evolutionary multi-objective optimizer (Giel, 2003) keeps every tradeoff it finds until a better one turns up. In HeuristicLib it is a configuration of `NSGA2`. Use it as a simple baseline for problems with several objectives and a small Pareto front.

## What does one step do?

<ConceptFlow :steps="[['Select', 'Take a random candidate from the archive'], ['Mutate', 'Flip each bit with a small probability'], ['Evaluate', 'Score the one child'], ['Replace', 'Add the child unless something dominates it, and drop what it dominates or equals']]">

The population is the archive. It starts with one candidate, grows with every new tradeoff and shrinks when a child dominates several members.

</ConceptFlow>

A child with the same objective vector takes the place of the older member, as Horoba and Neumann (2008) describe it. The search can therefore move on among equally good candidates. In the original algorithm of Giel (2003), the older member stays.

## Configure it

::: details Namespaces for the example
<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/GlobalSimpleEvolutionaryMultiObjectiveOptimizerDocumentationSpecs.cs#g-semo-imports{csharp}
:::

The example problem counts the ones at the start of a bit vector and the zeros at its end, and maximizes both (Laumanns et al., 2004).

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/GlobalSimpleEvolutionaryMultiObjectiveOptimizerDocumentationSpecs.cs#g-semo-problem{csharp}

These settings turn `NSGA2` into G-SEMO:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/GlobalSimpleEvolutionaryMultiObjectiveOptimizerDocumentationSpecs.cs#g-semo-run{csharp}

- `PopulationSize = 1` starts with one candidate and creates one child per generation.
- `RandomSelector` gives every member of the archive the same chance to be the parent.
- `SelectFirstParentCrossover` with a mutation rate of 1 makes every child a mutated copy of its parent.
- `NondominatedReplacer` keeps what no other candidate dominates. It ignores the requested number of survivors, so the population outgrows `PopulationSize`.

The front of this problem has eleven members, one for every number of leading ones from zero to ten. The run finds all of them.

## Watch the size of the archive

The archive has no size limit, so it can grow without end on problems with real-valued objectives. Every member takes time in each step, and with three or more objectives that time grows with the square of the number of members. Use [NSGA-II](./nsga-ii) when the population should keep a fixed size.

## Choose the next experiment

Each generation evaluates one candidate, so compare G-SEMO with [NSGA-II](./nsga-ii) under the [same evaluation budget](/examples/compare-algorithms#give-every-algorithm-the-same-budget), not after the same number of generations. [Track the hypervolume](/examples/multi-objective#track-progress-toward-the-front) to see how fast each front grows.

## References

- Giel, O. (2003). [Expected runtimes of a simple multi-objective evolutionary algorithm](https://doi.org/10.1109/CEC.2003.1299908). The 2003 Congress on Evolutionary Computation 3, 1918–1925.
- Horoba, C. and Neumann, F. (2008). [Benefits and drawbacks for the use of epsilon-dominance in evolutionary multi-objective optimization](https://doi.org/10.1145/1389095.1389224). Proceedings of the 10th Annual Conference on Genetic and Evolutionary Computation, 641–648.
- Laumanns, M., Thiele, L. and Zitzler, E. (2004). [Running time analysis of multiobjective evolutionary algorithms on pseudo-Boolean functions](https://doi.org/10.1109/TEVC.2004.823470). IEEE Transactions on Evolutionary Computation 8(2), 170–182.
