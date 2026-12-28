# Advanced concepts

Start here when you already have a working search and want to change its behavior or explain a result. A **configuration** describes the search. A **run** owns the progress and measurements of one execution.

Take the [architecture tour](./architecture-tour) to see why four requests for scores can lead to just three evaluations.

## What should change?

Suppose two stages of a search share the same mutator. Replacing it in just one stage would leave the other stage using the original. To change both together, select the shared mutator by identity. For a single setting such as population size, a record copy is enough.

| Goal                                      | Technique                                           | Worked example                                                                   |
| ----------------------------------------- | --------------------------------------------------- | -------------------------------------------------------------------------------- |
| Change one setting you can reach directly | Copy the record with `with`                         | [Try a smaller population](./#change-one-part-of-the-search)                     |
| Change every use of a shared operator     | Select the object once with `Substitute`            | [Rewrite both paths](./fundamentals/configurations#rewrite-a-shared-mutator)     |
| Apply two operators to each batch         | Pass the first result to the second                 | [Build a pipeline](./fundamentals/operator-composition#sequential-composition)   |
| Keep a fixed number of selected items     | Match the operator’s guarantees to the search space | [Check invariants](./fundamentals/invariants-and-validation#operator-invariants) |

## Why did the result change?

If the new search finishes sooner, it may have evaluated fewer candidates, reused cached scores or simply spent less time per call. Choose a measurement that can tell those explanations apart.

- **Work.** [Count candidates and time calls](./execution/observability-and-analysis#count-time-and-observe-an-operator). Count outside a cache to measure requests and inside it to measure misses.
- **Progress.** [Put two traces on the same axis](./execution/observability-and-analysis#put-two-traces-on-the-same-axis) to compare the best score ever evaluated with the scores of surviving candidates.
- **State.** [Follow a cycle across turns](./fundamentals/configurations#sharing-executors) to see which counters start fresh and which continue.

## Let a user choose the search

When the choice of algorithm comes from an editor or a file, use [configuration discovery and persistence](/guide/configuration/) to inspect the available components and build a search from the selected settings.

## Show a run to another program

When a web page or a notebook has to follow a run, [publish its results as tables](./execution/published-results).

## When to write a component

If the change fits an existing operator, wrapper or analyzer, keep the algorithm’s search loop. [Choose an extension point](/extend/#choose-an-extension-point) when the behavior you need is missing. For the implementation rules behind these examples, see the [contributor architecture guide](/contributing/architecture/).
