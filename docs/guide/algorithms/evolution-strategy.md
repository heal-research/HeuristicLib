# Evolution strategy

An evolution strategy creates a group of children by mutation and keeps the best candidates for the next generation. The decisive choice, plus or comma selection (Schwefel, 1981), is whether parents can compete with their children.

## Who can survive?

<script setup>
import SurvivorPool from "../../.vitepress/theme/figures/SurvivorPool.vue";
</script>

<SurvivorPool>

Minimize a score with two parents and four children. The outlined scores survive. Switch the rule while keeping all six scores fixed.

</SurvivorPool>

**Plus selection** lets a strong parent survive several generations. With fixed scores, the best value cannot get worse. **Comma selection** replaces every parent, even when all children are worse. This can move the population away from an early favorite. Record the [best score seen during the run](/examples/cookbook#record-improvements) if you need to recover it later.

## Set the two sizes

`PopulationSize` is the number of survivors. `NumberOfOffspring` controls how many new candidates compete. The [defaults](/reference/algorithms#evolutionstrategydefaults) keep 15 survivors and produce 100 children using plus selection.

`NumberOfOffspring` takes a count or a ratio. The integer `100` creates 100 children. The real number `7.0` creates seven children per survivor, so the ratio holds when you vary `PopulationSize`. A result between two whole numbers is rounded up.

For comma selection, create more children than there are places (Beyer and Schwefel, 2002). With equal sizes every child survives, so the scores cannot influence survival. Try doubling the child count while holding the evaluation budget fixed. Each generation will cost more, leaving fewer opportunities to update the population.

## Choose the next experiment

Choose a creator and a mutator for your candidate type. Crossover is optional. If a single fixed mutation strength makes progress early but overshoots near the optimum, try [self-adaptation](/examples/self-adaptation) in the Experimental package. If variables need to move together, compare [CMA-ES](./cma-es).

## References

- Beyer, H.-G. and Schwefel, H.-P. (2002). [Evolution strategies: A comprehensive introduction](https://doi.org/10.1023/A:1015059928466). Natural Computing 1(1), 3–52.
- Schwefel, H.-P. (1981). Numerical optimization of computer models. Wiley.
