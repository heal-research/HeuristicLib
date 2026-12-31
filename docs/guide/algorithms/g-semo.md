# G-SEMO

The global simple evolutionary multi-objective optimizer (Giel, 2003) keeps every tradeoff it finds until a better one turns up. It has no population size, crossover or mutation rate to choose. Use it as a simple baseline for problems with several objectives and a small Pareto front.

## What does one step do?

<ConceptFlow :steps="[['Select', 'Take a random candidate from the archive'], ['Mutate', 'Create one child from it'], ['Evaluate', 'Score the child'], ['Update', 'Add the child unless a member dominates it, and drop the members that it dominates or equals']]">

The population of each state is the archive. It starts with one candidate, grows with every new tradeoff and shrinks when a child dominates several members.

</ConceptFlow>

A child with the same objective vector takes the place of the older member, as Horoba and Neumann (2008) describe it. The search can therefore move on among equally good candidates. In the original algorithm of Giel (2003), the older member stays.

## Run it

::: details Namespaces for the example
<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/GsemoDocumentationSpecs.cs#g-semo-imports{csharp}
:::

The example problem counts the ones at the start of a bit vector and the zeros at its end, and maximizes both (Laumanns et al., 2004).

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/GsemoDocumentationSpecs.cs#g-semo-problem{csharp}

`GSEMO` needs a creator for the first candidate and a mutator:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/GsemoDocumentationSpecs.cs#g-semo-run{csharp}

The front of this problem has eleven members, one for every number of leading ones from zero to ten. The run finds all of them.

Prefer a mutator that can turn any candidate into any other one. `BitFlipMutator` can, because it flips each bit with a small probability. With a mutator that only takes small steps, the search can stop finding new members before it has the whole front.

## Create several children per step

Each step creates one child, as in the original algorithm. Set `BatchSize` to create and evaluate several children together. This pays off when an evaluation is slow and can [run in parallel](/guide/execution/running-algorithms#run-batches-in-parallel) or takes many candidates at once:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/GsemoDocumentationSpecs.cs#g-semo-batch{csharp}

The children enter the archive one after another, but all their parents come from the archive before the step. A larger batch can therefore need more evaluations for the same front. On the example problem with 20 bits, the median of 101 runs rose by 2% with a batch size of 10 and by 21% with 100.

`MaximumIterations` counts steps, so lower it when you raise the batch size. The run above evaluates at most 9,991 candidates: the first one, and ten in each of the other 999 steps.

## Watch the size of the archive

The archive has no size limit. On problems with real-valued objectives, nearly every child can be a new tradeoff, and the archive then grows until the run ends.

Each step compares its children with the members and copies the archive, so its time grows with the number of members. If every child is a new tradeoff, twice as many iterations take four times as long. A larger batch copies the archive less often but makes the same comparisons. On a desktop computer, such a run with an evaluation that costs almost nothing took less than a second for 10,000 iterations and about 20 seconds for 50,000. Beside a slow evaluation this hardly matters.

Memory can become a problem earlier if you keep all states of a run, because each state holds an archive of its own.

Use [NSGA-II](./nsga-ii) when the population should keep a fixed size.

## Choose the next experiment

Each iteration evaluates only `BatchSize` candidates, so compare G-SEMO with [NSGA-II](./nsga-ii) under the [same evaluation budget](/examples/compare-algorithms#give-every-algorithm-the-same-budget), not after the same number of iterations. [Track the hypervolume](/examples/multi-objective#track-progress-toward-the-front) to see how fast each front grows. The [defaults](/reference/algorithms#gsemodefaults) list the settings.

## References

- Giel, O. (2003). [Expected runtimes of a simple multi-objective evolutionary algorithm](https://doi.org/10.1109/CEC.2003.1299908). The 2003 Congress on Evolutionary Computation 3, 1918–1925.
- Horoba, C. and Neumann, F. (2008). [Benefits and drawbacks for the use of epsilon-dominance in evolutionary multi-objective optimization](https://doi.org/10.1145/1389095.1389224). Proceedings of the 10th Annual Conference on Genetic and Evolutionary Computation, 641–648.
- Laumanns, M., Thiele, L. and Zitzler, E. (2004). [Running time analysis of multiobjective evolutionary algorithms on pseudo-Boolean functions](https://doi.org/10.1109/TEVC.2004.823470). IEEE Transactions on Evolutionary Computation 8(2), 170–182.
