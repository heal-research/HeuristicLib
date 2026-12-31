# Multiobjective optimization with NSGA-II

Design a cylindrical container that holds more while using less material. Use NSGA-II (Deb et al., 2002) to find several tradeoffs, then [choose the cheapest design that meets a volume requirement](#choose-a-design).

[Follow NSGA-II through survivor selection](/guide/algorithms/nsga-ii) to see how it keeps different tradeoffs in the population.

## Why not just combine the objectives

A score such as `volume - 0.5 * material` turns the problem into a single-objective one. The weight then picks the answer, and you choose it before seeing the tradeoffs. A weighted sum also cannot reach designs on a concave part of the curve at any weight (Das and Dennis, 1997).

Multiobjective search returns the curve first, and you choose from it afterwards. Use a weighted sum when the domain supplies the weights, such as a real price. Use multiobjective search when the weights are a guess.

## Dominance and the Pareto front

One design **dominates** another when it is at least as good on every objective and strictly better on at least one. A design that no other design dominates is **nondominated**. The nondominated designs form the **Pareto front**.

<DominanceRegions>

The designs around A. Designs that cost less and hold less, or cost more and hold more, are not comparable with A. Both can belong to the front.

</DominanceRegions>

`MultiObjective` directions therefore have no total order comparer. The API does not invent a ranking to answer which candidate is best.

## Define the problem

Use a [.NET 10 console project](/guide/getting-started#create-the-project) with the core package. The download includes the search and choice of design. The optional hypervolume example later uses an additional package.

A candidate is a `RealVector` of radius and height. Evaluation returns two values.

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-problem{csharp}

`MultiObjective.Create` takes one direction per objective, in the order of the returned array. Directions can differ, so volume needs no rewrite as a minimization.

## Configure NSGA-II

`NSGA2` takes the same creator, crossover and mutator as a genetic algorithm. Parents and survivors are chosen by dominance, and the best fronts survive, so there is no `Elites` setting.

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-algorithm{csharp}

Both choices break ties by crowding distance and prefer candidates in sparse regions. This spreads the population along the front. With `dominateOnEqualities: false`, designs with equal values stay in the same front. The population size limits the resolution of the answer. A hundred candidates describe at most a hundred points.

## Run and read the front

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-front{csharp}

`ParetoFront.ExtractFrom` keeps the nondominated members of a population. Late in a run most of an NSGA-II population qualifies, but nothing guarantees it.

```
Nondominated: 100 of 100

 material    volume   radius   height    h/r
     69.2      43.6     2.10     3.14   1.50
    431.1     687.1     4.81     9.45   1.96
    713.9    1464.3     6.11    12.50   2.05
    994.6    2407.6     7.16    14.96   2.09
   1336.9    3750.7     8.25    17.54   2.13
   1608.7    4950.0     9.02    19.35   2.14
   1948.5    6597.9     9.92    21.33   2.15
   2161.7    7710.0    10.45    22.46   2.15
   2368.1    8836.8    10.88    23.74   2.18
```

Every row is a valid answer. The table shows nine of the 100.

<script setup>
import front from "../.vitepress/figures/multi-objective-front";
import ratio from "../.vitepress/figures/multi-objective-ratio";
import hyperVolume from "../.vitepress/figures/multi-objective-hypervolume";
</script>

<ScatterChart v-bind="ratio">

Height over radius for every design on the front. For a fixed volume the least material needs `h = 2r`.

</ScatterChart>

For a fixed volume, the cylinder with the least material has a height of twice its radius. The code does not state this, and the search finds it. Between about 340 and 1,020 units of material, `h/r` stays within a tenth of `2`. Toward the ends it drifts from `1.5` to `2.2`, because extreme designs have fewer neighbors to cross with and converge more slowly.

Check a front against such a property when you can derive one. A front that violates it has not converged, however smooth it looks.

## Choose a design

The front is the input to a decision. A requirement from the domain usually picks the design.

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-choice{csharp}

</ExampleFile>

```
Cheapest design holding at least 2000: radius 6.75, height 14.06, material 883.1
```

<ScatterChart v-bind="front">

The initial population and the final front of seed 5. The requirement picks one design from the front.

</ScatterChart>

The front is sorted by material, so the first design meeting the requirement is the cheapest one. Applying the requirement after the search also shows what relaxing it would save.

## Track progress toward the front

A single-objective run records a best-so-far curve. A multiobjective run has no single best, so it measures the front instead. The **hypervolume** (Zitzler and Thiele, 1998) is the area that the front dominates up to a fixed **reference point**. It grows only when a new design dominates area that no earlier design dominated.

<LineChart v-bind="hyperVolume">

The hypervolume of the nondominated designs that the populations of seed 5 held so far, with the reference point `(3000, 0)`. Most of the area is dominated within the first generations.

</LineChart>

The `HEAL.HeuristicLib.Experimental` package provides two analyzers that work by dominance:

- `TraceHyperVolume` records the hypervolume of the front accumulated from every evaluated candidate.
- `ParetoFrontAnalyzer` keeps that front as an archive, including designs the population later lost.

::: warning Experimental
These analyzers are in the Experimental package, whose API may change between prereleases. Add it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

The reference point must be worse than every relevant design on both objectives. Material stays below about 2790 within the bounds and volume is never negative, so `(3000, 0)` works here. Keep it fixed when you compare runs, because the hypervolume depends on it.

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-hypervolume{csharp}

For seed `5` it prints:

```
Hypervolume within   1000 evaluations: 14083000
Hypervolume within   5000 evaluations: 14112036
Hypervolume within  20000 evaluations: 14115801
Archived nondominated designs: 10157
```

The counting substitution is listed last, so it counts each evaluation before the trace reads the clock. A hypervolume that stops growing early is the multiobjective counterpart of a flat best-so-far curve. Compare configurations by their hypervolume at a common evaluation budget, with the same reference point, over several seeds.

## Reporting

Report the front, not one point from it. State every objective with its unit and direction, and record the seed. Two seeds give slightly different fronts.

Compare configurations by their fronts. A front that is better everywhere is a clear win. A front that is better in one region and worse in another is a tradeoff that needs a decision, not an average.

Continue with [Objectives and evaluated candidates](/guide/fundamentals/objectives) for dominance semantics, [Custom problem for production planning](/examples/custom-problem) for a problem type with domain data, or [Experiments](/guide/execution/experiments) to repeat this across seeds.

## References

- Das, I. and Dennis, J. E. (1997). [A closer look at drawbacks of minimizing weighted sums of objectives for Pareto set generation in multicriteria optimization problems](https://doi.org/10.1007/BF01197559). Structural Optimization 14(1), 63–69.
- Deb, K., Pratap, A., Agarwal, S. and Meyarivan, T. (2002). [A fast and elitist multiobjective genetic algorithm: NSGA-II](https://doi.org/10.1109/4235.996017). IEEE Transactions on Evolutionary Computation 6(2), 182–197.
- Zitzler, E. and Thiele, L. (1998). [Multiobjective optimization using evolutionary algorithms: A comparative case study](https://doi.org/10.1007/BFb0056872). Parallel Problem Solving from Nature – PPSN V, 292–301.
