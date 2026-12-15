# Hill climber

Start from one candidate and ask whether a small change improves it. For a route, the change could be [reversing a segment](../operator-playground). A successful move becomes the starting point for the next step.

## When should the search move?

<script setup>
import NeighborBatches from "../../.vitepress/theme/figures/NeighborBatches.vue";
</script>

<NeighborBatches>

The current score is 10 and smaller is better. Change the batch size to see which neighbors the search pays to evaluate. The eight illustrative scores stay fixed.

</NeighborBatches>

With `BatchSize = 1`, first improvement takes 9 after three evaluations. With two neighbors per batch it sees 9 and 7 together and takes 7. Best improvement spends eight evaluations to reach 3.

## Why do both directions sometimes agree?

The [defaults](/reference/algorithms#hillclimberdefaults) put all 100 sampled neighbors in one batch. Even `FirstImprovement` waits for that entire batch. Try a smaller `BatchSize` when scoring is expensive and improvements are common. Larger batches can help if evaluation runs efficiently in parallel.

## Interpret the stopping point

If none of the `MaxNeighbors` samples improves the incumbent, the run ends. Sampling can miss an improving move. Try more neighbors, a different mutator or several starting seeds before concluding the route cannot improve.

Read the final `SingleSolutionState` and compare against a [genetic algorithm](./genetic-algorithm) with the [same evaluation budget](/examples/compare-algorithms).
