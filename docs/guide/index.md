# How HeuristicLib works

HeuristicLib is a C# library for finding good solutions when there are too many possibilities to try them all. You describe what a valid solution looks like and how to score it. A search algorithm tries different solutions and uses those scores to decide what to try next.

To start coding, [build your first optimizer](/guide/getting-started). To see how a search works, follow a route through Berlin.

## A shorter route through Berlin {#the-model-in-one-sentence}

Imagine planning a round trip through 52 stops in Berlin. Visit each stop once and return to the start. The shorter the trip, the better. Here’s how the best route changed during one run of a genetic algorithm.

<script setup>
import tours from "../.vitepress/figures/traveling-salesperson-tours";
</script>

<TourPanels v-bind="tours">

Each panel shows the shortest route in that generation and its length. By generation 25, the distance had dropped from 25,193 to 12,175, less than half the starting distance.

</TourPanels>

1. **Start with a population.** The algorithm creates 300 routes. Each is a [candidate](/guide/fundamentals/objectives). All possible orderings of the 52 stops make up the [search space](/guide/fundamentals/search-spaces).
2. **Score each route.** The [problem](/guide/fundamentals/problems) adds up the distances, including the trip back to the start.
3. **Make the next generation.** The [genetic algorithm](/guide/fundamentals/algorithms) favors shorter routes when choosing parents. [Operators](/guide/fundamentals/operators) combine parts of those routes or reverse a stretch of one route.

After 1,000 generations, the best route measured 7,986. That’s about 6% longer than the known shortest route of 7,542.

[Run the Berlin example](/examples/traveling-salesperson) to see the C# code and the distances recorded along the way.

## Configurations and executors

You can run the same search twice with different random seeds. The **configuration** describes the algorithm and its settings. Each run has an **executor** that does the work and keeps track of its own progress.

<ConfigurationExecutors>

Switch between these two illustrative runs. Both have a limit of 200 generations. Each has its own cache so it can reuse a score if it encounters the same candidate again.

</ConfigurationExecutors>

### Try a different setting {#change-one-part-of-the-search}

To try the Berlin example with 100 routes per generation instead of 300, change one setting on a copy.

```csharp
var smaller = algorithm with { PopulationSize = 100 };
```

You can still run the original `algorithm`. To [compare the two fairly](/examples/compare-algorithms#give-every-algorithm-the-same-budget), give each the same number of route evaluations and repeat the comparison with several seeds.

## Where to go next {#choose-your-path}

- [Build your first optimizer](/guide/getting-started) in a .NET 10 console project.
- [Apply the same ideas to your own problem](./using) and compare runs.
- [Discover, build and save a search](/guide/configuration/) when the choices come from a user or a file.
- [Browse the examples](/examples/) to find a problem like yours.
