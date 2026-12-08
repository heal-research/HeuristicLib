# Multiobjective optimization with NSGA-II

Many decisions have goals that disagree. A cheaper design holds less. A faster schedule costs more. There is no single best answer, only a set of answers where improving one goal costs another.

This example designs a cylindrical container. It minimizes the wall material, maximizes the volume and returns the whole tradeoff curve.

## Why not just combine the objectives

A score such as `volume - 0.5 * material` turns the problem into a single-objective one. The weight then picks the answer, and you choose it before seeing the tradeoffs. A weighted sum also cannot reach designs on a concave part of the curve at any weight.

Multiobjective search returns the curve first, and you choose from it afterwards. Use a weighted sum when the domain supplies the weights, such as a real price. Use multiobjective search when the weights are a guess.

## Dominance and the Pareto front

One design **dominates** another when it is at least as good on every objective and strictly better on at least one. A design that no other design dominates is **nondominated**. The nondominated designs form the **Pareto front**.

<DominanceRegions>

The designs around A. Designs that cost less and hold less, or cost more and hold more, are not comparable with A. Both can belong to the front.

</DominanceRegions>

`MultiObjective` directions therefore have no total order comparer. The API does not invent a ranking to answer which candidate is best.

## Define the problem

A candidate is a `RealVector` of radius and height. Evaluation returns two values.

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-problem{csharp}

`MultiObjective.Create` takes one direction per objective, in the order of the returned array. Directions can differ, so volume needs no rewrite as a minimization.

## Configure NSGA-II

`NSGA2` takes the same creator, crossover and mutator as a genetic algorithm. Selection and replacement rank by dominance, and the replacer keeps the best fronts, so there is no `Elites` setting.

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-algorithm{csharp}

Both operators break ties by crowding distance and prefer candidates in sparse regions. This spreads the population along the front. The population size limits the resolution of the answer. A hundred candidates describe at most a hundred points.

## Run and read the front

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-front{csharp}

`ParetoFront.ExtractFrom` keeps the nondominated members of a population. Late in a run most of an NSGA-II population qualifies, but nothing guarantees it.

```
Nondominated: 100 of 100

 material    volume   radius   height    h/r
     87.7      61.9     2.39     3.46   1.45
    500.6     859.3     5.26     9.88   1.88
    932.9    2187.6     7.07    13.92   1.97
   1234.8    3331.5     8.09    16.20   2.00
   1622.7    5018.7     9.25    18.65   2.02
   1890.8    6311.8     9.94    20.35   2.05
   2151.7    7661.8    10.59    21.76   2.05
   2431.2    9202.3    11.24    23.20   2.06
   2713.6   10850.5    11.85    24.62   2.08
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

For a fixed volume, the cylinder with the least material has a height of twice its radius. The code does not state this, and the search finds it. Through the middle of the front, `h/r` stays within a few percent of `2`. The ends drift because extreme designs have fewer neighbors to cross with and converge more slowly.

Check a front against such a property when you can derive one. A front that violates it has not converged, however smooth it looks.

## Choose a design

The front is the input to a decision. A requirement from the domain usually picks the design.

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-choice{csharp}

```
Cheapest design holding at least 2000: radius 6.91, height 13.56, material 888.4
```

<ScatterChart v-bind="front">

The initial population and the final front of seed 5. The requirement picks one design from the front.

</ScatterChart>

The front is sorted by material, so the first design meeting the requirement is the cheapest one. Applying the requirement after the search also shows what relaxing it would save.

## Track progress toward the front

A single-objective run records a best-so-far curve. A multiobjective run has no single best, so it measures the front instead. The **hypervolume** is the area that the front dominates up to a fixed **reference point**. It grows only when a new design dominates area that no earlier design dominated.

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

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-hypervolume-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Examples/MultiObjectiveDocumentationSpecs.cs#multi-objective-hypervolume{csharp}

For seed `5` it prints:

```
Hypervolume within   1000 evaluations: 14881512
Hypervolume within   5000 evaluations: 14958095
Hypervolume within  20000 evaluations: 14968051
Archived nondominated designs: 15687
```

The counting substitution is listed last, so it counts each evaluation before the trace reads the clock. A hypervolume that stops growing early is the multiobjective counterpart of a flat best-so-far curve. Compare configurations by their hypervolume at a common evaluation budget, with the same reference point, over several seeds.

## Reporting

Report the front, not one point from it. State every objective with its unit and direction, and record the seed. Two seeds give slightly different fronts.

Compare configurations by their fronts. A front that is better everywhere is a clear win. A front that is better in one region and worse in another is a tradeoff that needs a decision, not an average.

Continue with [Objectives and evaluated candidates](/guide/fundamentals/objectives) for dominance semantics, [Custom problem for production planning](/examples/custom-problem) for a problem type with domain data, or [Experiments](/guide/execution/experiments) to repeat this across seeds.
