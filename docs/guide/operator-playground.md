# Operator playground

A delivery route must visit each stop exactly once and return to the start. How much can you change the trip with a single mutation?

<script setup>
import RouteMoves from "../.vitepress/theme/figures/RouteMoves.vue";
</script>

<RouteMoves>

Choose two positions in the original route. Orange letters mark the positions the operator touches. Dashed lines show new connections. The distance includes the trip back to the first stop.

</RouteMoves>

## Three moves to try

1. **Start with positions 2 and 5.** Switch between **Swap** and **Invert**. A swap exchanges D and E. Inversion also exchanges the two stops between them. The operators use the same endpoints but produce different routes.
2. **Change the end to 4.** Both moves give the same result. Reversing three stops leaves the middle one in place.
3. **Choose positions 1 and 6 and invert.** Every stop changes position, yet the total stays the same. Each leg runs in reverse. This works because the example uses straight-line distance. A one-way street could change the answer.

## Choose a mutator

Use `SwapMutator` to exchange two assignments. Use `InversionMutator` to reverse a stretch of a route. On a symmetric round trip, inversion preserves all distances inside the segment. Only the two connections at its boundaries can change the total. Reversing a segment this way is the inversion of Croes (1958), now known as the 2-opt move.

Both operators preserve the permutation. Neither guarantees a shorter route. The [hill climber](./algorithms/hill-climber) decides whether to accept the result.

The figure computes distances for six illustrative stops in your browser and rounds only for display. In C#, both operators draw two distinct positions uniformly at random. To try every pair of positions instead, search with [moves](./algorithms/hill-climber#search-with-moves). Try them in the [traveling salesperson example](/examples/traveling-salesperson), or return to [operators](./fundamentals/operators).

## References

- Croes, G. A. (1958). [A method for solving traveling-salesman problems](https://doi.org/10.1287/opre.6.6.791). Operations Research 6(6), 791–812.
