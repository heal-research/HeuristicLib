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

The [default selector](/reference/algorithms#nsga2defaults) chooses parents by the same two criteria. The final population can include several fronts, so extract the nondominated designs before choosing a result.

## Decide about equal designs

Two designs can have the same material and volume. By default, one of them counts as dominated, so that copies do not fill the first front. Set `DominateOnEqualities` to `false` to keep them in the same front.

This setting of `NSGA2` decides survival. `ParetoCrowdingTournamentSelector` has an option of the same name for choosing parents. `NSGA2.Create` and `NSGA2.For` give the default selector the value of the algorithm. When you construct `NSGA2` directly, change it using `with` or supply this selector yourself, set both. The same applies to a [configuration document](/guide/configuration/documents). If it sets only `DominateOnEqualities`, the selector keeps its default.

## Make a decision

If the container must hold at least 11 units, C is out and B is the better remaining choice in the small example. A different capacity requirement can lead to another choice on the same front.

[Compute the front](/examples/multi-objective#run-and-read-the-front), [choose a design](/examples/multi-objective#choose-a-design) or [track progress with hypervolume](/examples/multi-objective#track-progress-toward-the-front). [G-SEMO](./g-semo) keeps every tradeoff it finds instead of a population of fixed size.

## References

- Deb, K., Pratap, A., Agarwal, S. and Meyarivan, T. (2002). [A fast and elitist multiobjective genetic algorithm: NSGA-II](https://doi.org/10.1109/4235.996017). IEEE Transactions on Evolutionary Computation 6(2), 182–197.
