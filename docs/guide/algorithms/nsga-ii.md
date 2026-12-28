# NSGA-II

A container should hold more and use less material. A single score would require deciding how much extra volume is worth a unit of material. NSGA-II (Deb et al., 2002) keeps multiple tradeoffs available while the search runs.

## Which designs survive?

<DominanceRegions>

Compare every design to A. Moving left saves material. Moving up adds volume. A design in the upper left improves both objectives.

</DominanceRegions>

Suppose A uses 10 units of material and holds 12 units of volume. B uses 9 and holds 13. C uses 8 and holds 10. B dominates A. Choosing between B and C requires a preference, because C saves material but holds less.

## Fill a population

1. Group candidates into fronts. The first front contains candidates no other candidate dominates. Remove that group and repeat to find the next front.
2. Keep complete fronts in order while they fit.
3. When only part of a front fits, prefer candidates with more space around them in objective space. This **crowding distance** helps preserve distinct tradeoffs.

The [default selector and replacer](/reference/algorithms#nsga2defaults) use dominance and crowding. The final population can include several fronts, so extract the nondominated designs before choosing a result.

To keep every tradeoff instead of a fixed number of candidates, replace the replacer. [G-SEMO](./g-semo) is a small example.

## Make a decision

If the container must hold at least 11 units, C is out and B is the better remaining choice in the small example. A different capacity requirement can lead to another choice on the same front.

[Compute the front](/examples/multi-objective#run-and-read-the-front), [choose a design](/examples/multi-objective#choose-a-design) or [track progress with hypervolume](/examples/multi-objective#track-progress-toward-the-front).

## References

- Deb, K., Pratap, A., Agarwal, S. and Meyarivan, T. (2002). [A fast and elitist multiobjective genetic algorithm: NSGA-II](https://doi.org/10.1109/4235.996017). IEEE Transactions on Evolutionary Computation 6(2), 182–197.
