# Using HeuristicLib

Once you can [run the first optimizer](/guide/getting-started), try changing the problem it solves. Suppose a workshop makes stools, chairs, tables and shelves. It has a fixed number of hours for cutting and assembly. How many of each product should it make to earn the most profit?

## Turn a decision into a search

Each candidate gives four whole numbers, one per product. The search can choose 0 to 25 of each. The workshop has 160 hours for cutting and 140 for assembly. Every hour over either limit costs 100 points.

<CapacityBars>

Select **One more table**. Profit rises by 40, but the extra five assembly hours cost 500 points. Now try **All four products**. It fits, yet earns 12 less than the winning plan.

</CapacityBars>

Start with the [worked production plan](/examples/custom-problem), or use the same questions for your own project.

| Question                    | Decision in the workshop                  | Where to start                                                                      |
| --------------------------- | ----------------------------------------- | ----------------------------------------------------------------------------------- |
| What can change?            | The quantity of each product              | [Choose a search space](./fundamentals/search-spaces)                               |
| What makes a plan feasible? | Both machines have enough time            | [Define the problem](./fundamentals/problems)                                       |
| Which plan wins?            | The feasible plan with the highest profit | [Set the objective](./fundamentals/objectives)                                      |
| How can a plan change?      | Increase or decrease a product count      | [Choose compatible operators](./fundamentals/operators#choose-compatible-operators) |

## Run a first comparison

Choose a [baseline algorithm](./fundamentals/algorithms#choose-a-starting-point). If a small change to one candidate is meaningful, a [hill climber](./algorithms/hill-climber) is a useful first test. If combining parts of different candidates makes sense, try a [genetic algorithm](./algorithms/genetic-algorithm) too.

1. [Run to completion](./execution/running-algorithms#run-to-completion-or-stream) and check the returned [search state](./execution/search-states). For the workshop, recompute hours and profit from the winning quantities.
2. [Record the seed](./execution/randomness) so you can replay a surprising result. Keep the data and settings alongside it.
3. [Repeat the search](./execution/experiments#repeat-a-configuration) with several seeds. Compare the spread of results under the [same evaluation budget](/examples/compare-algorithms#give-every-algorithm-the-same-budget).

## When you need more control

If you want to measure work inside the search or change several parts of an existing algorithm, continue to [Advanced concepts](./advanced). For a new representation or a custom search step, see [Extending HeuristicLib](/extend/).
