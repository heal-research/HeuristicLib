# Follow a score through HeuristicLib

A search asks for four scores. The problem computes three. Both counts are correct. To see why, follow the same candidate from a configuration to a measurement.

## 1. Describe the search

Think of the route from the [operator playground](./operator-playground) as candidate A. Suppose the search tries A, then B, then A again, then C. Each request contains one route. The distances stay fixed and the cache has room for all three routes.

The algorithm holds an evaluator. Wrapping that evaluator in a cache adds another node to the configuration. You can place a counter on either side of the cache. [Substitution](./fundamentals/configurations#rewrite-a-shared-mutator) lets you install a wrapper even when the target sits several levels below the algorithm.

## 2. Run the same requests twice

<script setup>
import EvaluationTour from "../.vitepress/theme/figures/EvaluationTour.vue";
</script>

<EvaluationTour>

Select request **3 · A**, then move the counter. Each choice replays the same requests from an empty cache. **Configuration** shows the planned call path. **Execution** shows cumulative counts. Dashed boxes mark the steps skipped on this request.

</EvaluationTour>

The first A reaches the problem. The cache keeps the returned score. On the second A, the cache returns that score directly. The search still receives an answer. Only the outer counter sees this request.

Changing placement means creating a different configuration and starting a fresh run. The counters and cached values belong to the execution. [Compare two runs](./#configurations-and-executors) to see how the same configuration gives rise to separate state.

## 3. Decide what to report

| Question after request four             | Observe                         | Result       |
| --------------------------------------- | ------------------------------- | ------------ |
| How many scores did the search request? | Outside the cache               | 4            |
| How many routes did the problem score?  | Inside the cache                | 3            |
| How much work did the cache avoid?      | Difference between those counts | 1 evaluation |

With batches, an invocation can carry many candidates. Choose a [candidate count or an invocation count](./execution/observability-and-analysis#decide-what-counts-as-work) before interpreting the difference.

## 4. Connect an analyzer

A counter gives a total. A best-so-far analyzer also needs the evaluated candidates. During run creation HeuristicLib can insert an observation wrapper at a selected evaluator. The wrapper forwards the call, then reports its result to the analyzer. The analyzer updates its trace, which you read from that run.

<ObservationFlow>

Follow a batch through the observer. The search receives the evaluated candidates even when none improves the best score.

</ObservationFlow>

Try the [best-so-far recipe](/examples/cookbook#record-improvements). For precise control over which evaluators report, see [evaluator selection](./execution/observability-and-analysis#best-so-far-selection-and-placement). For details on how an executor is created, see [execution resolution](/contributing/architecture/execution-resolution).
