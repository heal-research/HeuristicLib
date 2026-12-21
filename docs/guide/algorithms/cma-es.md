# CMA-ES

Suppose two settings must move together. Increasing either one alone makes the score worse. CMA-ES learns which combinations of changes work well by sampling a population of real vectors and updating the distribution that generated them (Hansen and Ostermeier, 2001).

## Watch the population turn

<script setup>
import CmaSamples from "../../.vitepress/theme/figures/CmaSamples.vue";
</script>

<CmaSamples>

Six real vectors per generation. The dashed line marks the valley along y = x + 1. The optimum is at (1, 2). The search space plot uses fixed bounds. The population plot fits the current sample.

</CmaSamples>

Compare generations 25 and 50. Use the fixed axes to judge distance traveled. Use the magnified view to see whether the candidates spread farther **along** the valley than across it. A cloud that fills the right plot can already occupy a tiny area on the left.

## What does the algorithm learn?

The **mean** locates the center of the next sample. The **step size** sets the overall scale. The **covariance matrix** shapes the cloud, allowing a long step in one direction and a short step in another. Selection gives the better samples more influence on the next update.

## Choose an initial scale

Construct `CMAEvolutionStrategy` directly. It needs no crossover or mutator. By default each initial step size is 30% of that variable’s range, as Hansen (2016, Figure 6) recommends. For bounds from −5 to 5 this gives 3. If you already have a promising starting point, [choose a smaller initial spread](../fundamentals/algorithms#choose-where-it-starts).

[Run the six-candidate example](../fundamentals/algorithms#run-the-example) and check [why it stopped](../fundamentals/algorithms#know-when-it-ends). For non-vector candidates, consider a [general evolution strategy](./evolution-strategy).

## References

- Hansen, N. (2016). [The CMA evolution strategy: A tutorial](https://arxiv.org/abs/1604.00772). arXiv:1604.00772.
- Hansen, N. and Ostermeier, A. (2001). [Completely derandomized self-adaptation in evolution strategies](https://doi.org/10.1162/106365601750190398). Evolutionary Computation 9(2), 159–195.
