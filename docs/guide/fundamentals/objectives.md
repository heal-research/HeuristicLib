# Objectives and evaluated candidates

A score only tells you who wins when you know what the score means. A shorter tour is better, while a production plan should earn more profit. The objective supplies that direction.

<ConceptFlow :steps="[['Candidate', 'A proposed tour'], ['Evaluation', 'Sum its distances'], ['Objective vector', 'One value, the tour length']]">

An evaluated candidate pairs the original tour with its vector. Ranking can reuse that pair without measuring the route again.

</ConceptFlow>

## Single objective

A single objective problem still returns an objective vector with one value. Its objective defines whether smaller or larger values are better.

```csharp
objective: SingleObjective.Minimize
```

Rank by the problem's total order when selecting the best result. `GetRequiredTotalOrder()` returns its comparer, which already understands the objective direction, and throws for an objective without one:

```csharp
var best = state.Population.EvaluatedCandidates
    .MinBy(
        candidate => candidate.ObjectiveVector,
        problem.Objective.GetRequiredTotalOrder())!;
```

Avoid comparing raw values with `<` or `>` in generic code because that silently assumes minimization.

## Multiple objectives

A multiobjective vector might contain cost, duration and emissions. One candidate can be better on cost while another is better on emissions, so there may be no single best answer.

A candidate **dominates** another when it is no worse on every objective and better on at least one. Candidates that are not dominated form a Pareto front. Algorithms such as NSGA-II approximate that front and preserve a diverse set of tradeoffs.

<DominanceRegions>

For a container, prefer less material and more volume. A design above and to the left of A improves both. A larger container that also costs more leaves a choice for the designer.

</DominanceRegions>

Use `MultiObjective.Create` to specify the directions. Its directions have no total order. `HasTotalOrder` is false, `TotalOrderComparer` is null and `GetRequiredTotalOrder()` throws.

- To keep the tradeoffs, use `ParetoFront.ExtractFrom` to select the nondominated members.
- To order a report, supply an explicit comparer such as `LexicographicComparer`. Keep that display choice separate from the optimization objective.

[Choose a design from an NSGA-II run](/examples/multi-objective#choose-a-design) shows how a volume requirement narrows the front.

### Without a total order

Algorithms and operators differ in what they ask of the objective:

- **Comparing two candidates** works with dominance. `TournamentSelector`, `HillClimber`, `OrderedParentPairsSelector` and the improvement criteria of a refiner use the total order when there is one and dominance otherwise. Two candidates that trade one objective for another then count as neither better nor worse. `ObjectiveVector.IsBetterThan(other, objective)` applies the same rule in your own operators, and `ObjectiveDirections.HasTotalOrder` tells whether the objective defines a total order.
- **Ranking candidates** needs a total order. Elitism, `EvolutionStrategy`, `CMAEvolutionStrategy`, `BestSelector`, the rank selectors and `StagnationTerminator` are [refused before the run](/guide/fundamentals/invariants-and-validation#settings) on a problem without one.
- **Combining repeated evaluations** works without one only by the mean. `RepeatingEvaluator` takes the best, worst or median of the vectors the repetitions produced by the total order, so these aggregators are refused before the run on a problem without one. They do not combine the best values of separate objectives, which would report a vector that no repetition produced and that can dominate every one that did. The mean of each objective estimates the expected outcome instead and does not claim to be one, so it serves every objective. A custom `IObjectiveVectorAggregator` states through `RequiresTotalOrder` whether it needs the problem's total order.

Dominance decides fewer comparisons as the number of objectives grows or the search nears the Pareto front. A tournament then comes close to a random pick, and a hill climber often stops early because few neighbors dominate its solution. Prefer `NSGA2` to search for a front.

When dimension priority is deliberate, `LexicographicComparer` compares objectives in the supplied `order`, or ascending index order when it is omitted. A supplied order must contain every objective index exactly once. Duplicate, missing or out-of-range indices, including an order of the wrong length, are rejected at construction. The comparer snapshots both the directions and order. Supplying this comparer to analysis changes that analysis's ordering, not the problem's optimization objective.

## Evaluated candidates

An evaluated candidate contains:

- the original candidate
- its objective vector

Treat the pair as one result. If a candidate changes, it must be evaluated again. Mutation and crossover should produce a new candidate rather than modifying a candidate already paired with objective values.

## Reporting results

For a single objective run, report at least the best candidate, objective value, seed and algorithm configuration. For a multiobjective run, report the nondominated set and keep every objective label and unit visible.

Repeated experiments should summarize distributions across runs. A median and spread are more informative than the best value from one lucky seed.

## Next steps

- [Operators](/guide/fundamentals/operators) continues the guide with the roles that produce and change candidates.
- [Experiments](/guide/execution/experiments) summarizes repeated runs.
