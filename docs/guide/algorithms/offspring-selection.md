# Offspring selection

A genetic algorithm can fill its next population even when most children are worse than their parents. Offspring selection (Affenzeller and Wagner, 2005) adds a test for each child and may generate several batches to fill the same places.

## Would this child pass?

<script setup>
import SelectionThreshold from "../../.vitepress/theme/figures/SelectionThreshold.vue";
</script>

<SelectionThreshold>

Minimize a score. The parents score 2 and 10. Their child scores 6. Move the comparison factor from 0 to 1 to make the test stricter.

</SelectionThreshold>

At 0.25 the threshold is 8, so the child succeeds. At 0.5 the threshold is 6. The child ties and fails. At the default factor of 1, every successful child must beat 2.

## Account for the extra work

Suppose 120 attempts produce a generation of 30 members. Its **selection pressure** is 4. Another generation of the same size might take 300 attempts. Comparing only the number of generations would hide that difference.

- `SuccessRatio` controls how much of the population must come from successful offspring.
- `OffspringBatchSize` controls the size of each new group of attempts.
- `MaximumSelectionPressure` limits the search for successful offspring. Once reached, the algorithm fills remaining places and ends after the generation. The final count can exceed the threshold.

## Read the result

Check the attempt count in `OffspringSelectionState` alongside the best score. Rising pressure with little progress means successful children are getting expensive. [Plot pressure over a run](/examples/offspring-selection) and compare with a [standard genetic algorithm](./genetic-algorithm) under the same evaluation budget.

## References

- Affenzeller, M. and Wagner, S. (2005). [Offspring selection: A new self-adaptive selection scheme for genetic algorithms](https://doi.org/10.1007/3-211-27389-1_52). Adaptive and Natural Computing Algorithms, 218–221.
