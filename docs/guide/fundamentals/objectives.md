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

A candidate **dominates** another if it is at least as good on every objective and better on one. The nondominated candidates form a Pareto front. [Compare designs by material and volume](../algorithms/nsga-ii) to see how NSGA-II preserves tradeoffs.

Use `MultiObjective.Create` to specify the directions. Its directions have no total order. `HasTotalOrder` is false, `TotalOrderComparer` is null and `GetRequiredTotalOrder()` throws.

- To keep the tradeoffs, use `ParetoFront.ExtractFrom` to select the nondominated members.
- To order a report, supply an explicit comparer such as `LexicographicComparer`. Keep that display choice separate from the optimization objective.

[Choose a design from an NSGA-II run](/examples/multi-objective#choose-a-design) shows how a volume requirement narrows the front.

### Without a total order

Algorithms and operators differ in what they ask of the objective:

- **Pairwise comparison.** `TournamentSelector`, `HillClimber`, `OrderedParentPairsSelector` and refiner improvement criteria use the total order when available, otherwise dominance. Use `ObjectiveVector.IsBetterThan(other, objective)` for the same behavior.
- **Ranking candidates** needs a total order. Elitism, `EvolutionStrategy`, `CMAEvolutionStrategy`, `BestSelector`, the rank selectors and `StagnationTerminator` are [refused before the run](/guide/fundamentals/invariants-and-validation#settings) on a problem without one.
- **Repeated evaluations.** `RepeatingEvaluator` needs a total order for best, worst or median because it ranks whole vectors. Picking each coordinate’s best could invent an impossible result. The componentwise mean estimates expected values without ranking. Custom aggregators declare `RequiresTotalOrder`.

Near the front, few neighbors dominate the current candidate. Hill climbing can stall and tournaments approach random selection. Prefer `NSGA2` for tradeoffs.

`LexicographicComparer` snapshots the directions and priority order. Supply each index exactly once or accept ascending order. Using it in analysis leaves the optimization objective unchanged.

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
