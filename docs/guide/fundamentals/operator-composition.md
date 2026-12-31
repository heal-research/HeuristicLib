# Operator composition

Combine existing operators when you want to change how a search step works. For example, you can choose a different mutator for each child, apply one with a fixed probability or run two in sequence.

<CompositionTrees>

Four compositions as trees. The composed configuration sits on top and holds its children as parameters.

</CompositionTrees>

## Choose a composition

Find your idea in the first column and the operator you want to change in the header. The result is again an operator of the same role, so you can combine compositions. Only the rows that start with "Use as" change the role.

- ✓ means that the role supports the composition.
- (✓) means that you also name a second operator, because the role has no neutral result or needs a partner.

<div class="hl-role-matrix">

| Idea                                                                                               | Creator | Crossover | Mutator | Refiner | Evaluator | Selector | Replacer | Interceptor | Terminator |
| -------------------------------------------------------------------------------------------------- | ------- | --------- | ------- | ------- | --------- | -------- | -------- | ----------- | ---------- |
| [Choose for each item](#weighted-alternatives)<br>`ChoosePerItemOperator`                          | ✓       | ✓         | ✓       | ✓       | ✓         |          |          |             |            |
| [Choose for each call](#weighted-alternatives)<br>`ChoosePerInvocationOperator`                    | ✓       | ✓         | ✓       | ✓       | ✓         | ✓        | ✓        | ✓           | ✓          |
| [Take turns](#take-turns)<br>`CycleWith`                                                           | ✓       | ✓         | ✓       | ✓       | ✓         | ✓        | ✓        | ✓           | ✓          |
| [Apply at a rate](#conditional-application)<br>`AppliedAtRate`                                     |         | ✓         | ✓       | ✓       |           |          |          | ✓           |            |
| [Apply when a trigger fires](#on-a-trigger)<br>`AppliedWhen`                                       | (✓)     | ✓         | ✓       | ✓       | (✓)       | (✓)      | (✓)      | ✓           | ✓          |
| [Apply to some candidates](#on-a-condition)<br>`AppliedIf`                                         |         |           | ✓       | ✓       | (✓)       |          |          |             |            |
| [Run in sequence](#sequential-composition)<br>`Then`                                               |         |           | ✓       | ✓       |           |          |          | ✓           |            |
| [Repeat on its own result](#repeat-an-operator)<br>`AsIterated`                                    |         |           | ✓       | ✓       |           |          |          | ✓           |            |
| [Always mutate the result](#transformed-operators)<br>`TransformWith(mutator)`                     | ✓       | ✓         | ✓       | ✓       |           |          |          |             |            |
| [Always refine the result](#transformed-operators)<br>`TransformWith(refiner)`                     | ✓       | ✓         | ✓       | ✓       |           |          |          |             |            |
| [Keep the best of several trials](#keep-the-best-of-several-trials)<br>`BestOf`                    | ✓       | ✓         | ✓       | ✓       |           |          |          |             |            |
| [Keep only improvements](#improvement-checking)<br>`CheckedForImprovement`                         |         |           | ✓       | ✓       |           |          |          |             |            |
| [Use as a mutator](#use-an-operator-in-another-role)<br>`AsMutator`                                | ✓       | (✓)       |         | ✓       |           |          |          |             |            |
| [Use as a refiner](#use-an-operator-in-another-role)<br>`AsRefiner`                                |         |           | ✓       |         |           |          |          |             |            |
| [Use as a replacer](#use-an-operator-in-another-role)<br>`AsReplacer`                              |         |           |         |         |           | ✓        |          |             |            |
| [Retry failed calls](#retry-failed-calls)<br>`Retry`                                               | ✓       | ✓         | ✓       | ✓       | ✓         | ✓        | ✓        | ✓           | ✓          |
| [Name for selection](#observation-and-inspection-boundaries)<br>`Named`                            | ✓       | ✓         | ✓       | ✓       | ✓         | ✓        | ✓        | ✓           | ✓          |
| [Count, time or observe](#observation-and-inspection-boundaries)<br>`Counted`, `Timed`, `Observed` | ✓       | ✓         | ✓       | ✓       | ✓         | ✓        | ✓        | ✓           | ✓          |

</div>

`ChoosePerItemOperator`, `ChoosePerInvocationOperator`, `CycleWith` and `Then` take any number of operators in one list. The other compositions hold one operator for each of their parts. Give them a composition when a part needs several, as in `crossover.TransformWith(repair.Then(simplification))`.

### Compositions for one role

Some ideas make sense for a single role:

| Role       | Idea                                                                       | Helper                                      |
| ---------- | -------------------------------------------------------------------------- | ------------------------------------------- |
| Creator    | [Start with known candidates](#specialized-wrappers)                       | `SeededWith`                                |
| Evaluator  | [Reuse earlier results](#evaluations-of-a-refined-candidate)               | `Cached`                                    |
| Evaluator  | [Stop evaluating after a limit](#evaluations-of-a-refined-candidate)       | `LimitEvaluations`                          |
| Evaluator  | [Evaluate several times and aggregate](#specialized-wrappers)              | `AsRepeated`                                |
| Evaluator  | [Score a refined copy of the candidate](#refinement-evaluation)            | `AppliedAfterRefinement`                    |
| Evaluator  | [Report quality relative to the best known](#specialized-wrappers)         | `ScaledToBestKnown`                         |
| Selector   | [Share the parent pairs among several selectors](#combined-selectors)      | `MixedWith`, `MixedSelector`                |
| Selector   | [Select from the picks of another selector](#combined-selectors)           | `Among`                                     |
| Selector   | [Take each parent of a pair from its own selector](#combined-selectors)    | `PairWith`                                  |
| Selector   | [Always include the best candidates](#specialized-wrappers)                | `CombinedWithElites`                        |
| Selector   | [Control the parents of a pair](#specialized-wrappers)                     | `DistinctParentPairs`, `OrderedParentPairs` |
| Selector   | [Select on one of several objectives](#specialized-wrappers)               | `OnObjective`                               |
| Terminator | [Stop when any or all of several conditions hold](#terminator-composition) | `Or`, `And`                                 |

`MixedSelector`, `Or` and `And` also take any number of operators. Whole [algorithms](./algorithms) compose with `Then`, `CycleWith` and `TerminatedBy`, and [budgets](#budgets-on-operator-work) stop them after a given amount of operator work.

For a policy that is missing here, [write a composition](/extend/writing-compositions).

## Cardinality conventions

Operator roles usually follow these cardinality conventions:

1. A creator returns the requested number of candidates.
2. An evaluator returns one objective vector for each supplied candidate in the same order.
3. A crossover returns one candidate for each supplied parent group.
4. A mutator returns one candidate for each supplied candidate.
5. A selector and replacer return the requested number of evaluated candidates.

These are conventions rather than universal restrictions. A specialized operator may intentionally change cardinality when its owning algorithm supports that behavior. For example, a replacer could return more candidates than requested to grow a population.

Individual composition policies may require a stronger contract. A composition must document such a requirement when its coordination behavior depends on cardinality.

## Weighted alternatives

Should every item choose independently, or should the whole batch follow one policy?

<ChoiceGranularity>

One mutation call of six candidates with two children, A and B. `ChoosePerItemOperator` draws for each candidate and calls each chosen child once. `ChoosePerInvocationOperator` draws once for the call.

</ChoiceGranularity>

**Per item.** `ChoosePerItemOperator` groups items by child, calls each selected child once and restores input order. Each item must yield one result. Items are requested candidates, crossover parent groups or individual inputs to mutation, evaluation or refinement.

**Per invocation.** `ChoosePerInvocationOperator` passes the entire input and generator to one child. This works for any operation, including selectors and custom operators. To divide one selection among several selectors, use a [mixed selector](#combined-selectors).

### Set the weights

Both forms reject an empty child collection. Supply one weight per child or omit the weights for uniform choice. The configuration preserves the original weights and the executor prepares them once for sampling.

::: details How unusual weights affect selection

- Positive finite weights participate proportionally.
- Any positive infinity restricts the choice to the positive-infinity entries, uniformly.
- Zero, negative values, negative infinity and `NaN` exclude a child when another child is selectable.
- If no weight is selectable, the choice is uniform across all children.

:::

```csharp
var creator = ChoosePerItemOperator.Create(
    [uniformCreator, normalCreator],
    [0.75, 0.25]);

var mutator = ChoosePerItemOperator.Create(
    [smallMutation, largeMutation],
    [0.8, 0.2]);

var selector = ChoosePerInvocationOperator.Create(
    [tournamentSelector, proportionalSelector],
    [0.6, 0.4]);

var evaluator = ChoosePerInvocationOperator.Create(
    [exactEvaluator, surrogateEvaluator],
    [0.1, 0.9]);
```

### Apply an operator at a rate {#conditional-application}

`AppliedAtRate` chooses between an operator and a fallback. Use it to spend an expensive refinement on a fraction of the population.

| Operator                                 | One decision per | When skipped                                          |
| ---------------------------------------- | ---------------- | ----------------------------------------------------- |
| `mutator.AppliedAtRate(mutationRate)`    | Candidate        | `NoChangeMutator` keeps the candidate                 |
| `crossover.AppliedAtRate(crossoverRate)` | Parent group     | `SelectFirstParentCrossover` returns the first parent |
| `refiner.AppliedAtRate(refinementRate)`  | Candidate        | `NoChangeRefiner` keeps the candidate                 |
| `interceptor.AppliedAtRate(rate)`        | Call             | `IdentityInterceptor` keeps the state                 |

A [transformed operator](#transformed-operators) always applies its transformation.

## Apply an operator only sometimes

### On a trigger

`AppliedWhen` runs a call only when a trigger fires:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorCompositionDocumentationSpecs.cs#trigger{csharp}

Without `otherwise`, a crossover returns the first parents, a mutator or refiner keeps its candidates, an interceptor keeps the state and a terminator does not stop. Creators, evaluators, selectors and replacers have no neutral result, so they always name the operator for the other calls.

The trigger is checked once per call. A genetic algorithm calls its refiner once per generation, but ALPS calls it once per layer, so `EveryNthIteration(10)` fires several times per generation there. Use a trigger on a [clock](/reference/glossary#clock) when the calls do not match the iterations.

### On a condition

`AppliedIf` decides for each candidate and keeps the order of the batch. Name the operator for the other candidates with `otherwise`. A mutator or refiner can omit it and then leaves them unchanged. An evaluator always names one, for example an evaluator that returns a penalty.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorCompositionDocumentationSpecs.cs#condition{csharp}

`OutsideSearchSpaceCondition` and `InSearchSpaceCondition` ask the search space of the run. Implement `ICandidateCondition<TCandidate>` for a rule of your own.

[Validation](./invariants-and-validation#operator-invariants) accepts a repair with `AppliedIf` when the condition covers every candidate outside the search space, as `OutsideSearchSpaceCondition` does, or when both operators repair. It checks the requirements of `otherwise` as if that operator could receive any candidate, so it can reject an operator there that would only get valid ones.

## Take turns

`CycleWith` uses the next operator for every call and starts over after the last one. With a trigger, an operator keeps its turn until the trigger fires:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorCompositionDocumentationSpecs.cs#cycle{csharp}

Like a trigger, a turn counts calls and not generations. [`CycleAlgorithm`](./algorithms) takes turns between whole algorithms.

## Sequential composition

`PipelineOperator` passes the complete result of each operator to the next one in order. It chains mutators, refiners and interceptors. Each stage draws from its own random stream, forked by its position.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorCompositionDocumentationSpecs.cs#chain-list{csharp}

The three forms are equal. `Then` takes any number of operators, and on a pipeline it adds them to the list of that pipeline. The steps therefore stay on one level, with paths such as `ChildOperators[2]`.

::: details When a group should stay together
`first.Then(second)` creates a new pipeline that holds the steps. To observe, count or time a group as a whole, keep it as one step with `PipelineOperator.Create(group, third)`, or give it a name with `group.Named("exploration")` before the next `Then`. A pipeline passed as an argument, as in `first.Then(group)`, also stays one step.
:::

`CycleWith`, `Or`, `And` and the [`MixedWith`](#combined-selectors) of selectors join their lists in the same way, and so do `Then` and `CycleWith` of algorithms. `CycleWith` with a trigger starts a new cycle, because it has its own turn length. A cycle of algorithms with a limit stays one turn of the next cycle.

Ordering is semantically significant and a stage may appear more than once, so `repair`, `simplification`, `parameter fitting`, `simplification` is an ordinary configuration rather than a special case.

Selectors and replacers have no pipeline, because each stage would need its own population and count. [Combined selectors](#combined-selectors) covers the common cases.

A pipeline stage may change cardinality when the following stages and owning algorithm support it. Pipeline composition itself does not need to restore a relationship with the original input positions.

Creators do not form a natural pipeline because a creator does not consume candidates from another creator. Crossovers also consume parent groups rather than candidates produced by another crossover. [Transformed operators](#transformed-operators) cover the common postprocessing need for these roles.

### Repeat an operator

`IteratedOperator` feeds each result back to its child with a fresh random fork. It runs exactly `Iterations` times, even when a candidate stays unchanged.

```csharp
var refiner = IteratedOperator.Create(parameterFitting, iterations: 5);
var fluentRefiner = parameterFitting.AsIterated(5);
```

## Keep the best of several trials

`BestOf` runs an operator several times on the same input and keeps the best candidate for each item. It works for creators, crossovers, mutators and refiners:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorCompositionDocumentationSpecs.cs#best-of{csharp}

With two or more trials, every trial is evaluated. Five trials therefore cost five evaluations per candidate, and the algorithm evaluates the kept candidate again. The shared cache above avoids the repeated evaluation.

To try several operators and keep the best result, combine it with a cycle: `a.CycleWith(b, c).BestOf(3)` runs `a`, `b` and `c` once each.

::: warning Repair before you evaluate
`BestOf` and `CheckedForImprovement` evaluate the candidates of the operator inside them. When that operator can leave the search space, put the repair inside, as in `mutator.Then(repair).BestOf(3)`. In `mutator.BestOf(3).Then(repair)` the repair comes after the evaluation. Validation does not report this order, although the problem then receives invalid candidates.
:::

## Refiner composition

### What refinement costs

**Refinement can dominate runtime.** In one genetic algorithm benchmark, numeric parameter fitting consumed 96–99% of runtime. Adjust `refiner.AppliedAtRate(refinementRate)` first, then the iteration count.

::: details Benchmark conditions
With 80 candidates, 30 generations and five `NumericParameterFittingRefiner` iterations, refinement slowed the run by a factor of 45 to 120 across datasets of 200 to 20,000 rows. Each other role took under 2%.
:::

### Improvement checking

`ImprovementCheckingOperator` keeps the original candidate when the result of a refiner or mutator fails the acceptance criterion.

```csharp
var refiner = parameterFitting.CheckedForImprovement();
```

```text
Evaluate the original candidate
→ Mutate or refine it
→ Evaluate the changed candidate
→ Return whichever one the criterion preferred
```

The wrapper returns an ordinary candidate. An unchanged score fails a strict improvement check.

`Criterion` decides what counts as an improvement:

| Criterion                              | Keeps the changed candidate when                                     |
| -------------------------------------- | -------------------------------------------------------------------- |
| `StrictlyBetter`                       | It is strictly better                                                |
| `NotWorse`                             | It is better or equally good                                         |
| `Dominance`                            | It is at least as good on every objective and better on at least one |
| `MinimumImprovement(delta)`            | Every objective improved by at least `delta`                         |
| `MinimumRelativeImprovement(fraction)` | Every objective improved by at least `abs(original) * fraction`      |

`StrictlyBetter` is the default. It and `NotWorse` use the problem’s total order or [dominance](./objectives#without-a-total-order). Even `NotWorse` rejects incomparable tradeoffs. Accepting them requires a custom criterion.

```csharp
parameterFitting.CheckedForImprovement(ImprovementChecking.MinimumImprovement(0.01))
```

Set a positive margin to filter out noise. The threshold follows each objective’s direction. Zero allows ties and negative values allow bounded worsening. A step from an infinite value to a better finite one satisfies `MinimumRelativeImprovement` at any fraction. `NaN` never counts as an improvement under a margin.

Implement `IImprovementCriterion` for a custom rule. Here only the first objective must improve by a margin, while selection still ranks the full vector.

<<< ../../../test/HeuristicLib.Tests.Docs/Extending/ImprovementCriterionDocumentationSpecs.cs#improvement-criterion-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Extending/ImprovementCriterionDocumentationSpecs.cs#improvement-criterion-type{csharp}

Pass it to `CheckedForImprovement` like a built-in criterion. A criterion is a plain decision over objective vectors, so it can also be called directly, for example in a test:

<<< ../../../test/HeuristicLib.Tests.Docs/Extending/ImprovementCriterionDocumentationSpecs.cs#improvement-criterion-usage{csharp}

Apply the margin in the objective's direction, as the built-in criteria do, so that a positive margin always means "better by at least this much".

A criterion is a configuration. [Declare its settings](/extend/declaring-parameters) to change them by path, as `Criterion.Delta` does for a built-in margin, and [give it an identifier](/extend/configuration) to save it in documents. The aggregator of a `RepeatingEvaluator` and the key selector of a `CachingEvaluator` work the same way.

Nesting decides where acceptance happens, and the two orders run different searches:

```csharp
parameterFitting.CheckedForImprovement().AsIterated(5)  // memetic hill climb
parameterFitting.AsIterated(5).CheckedForImprovement()  // accept the final result once
```

A refinement that has to pass through a worse candidate to reach a better one is rejected by the first, because the uphill step never survives its round, and kept by the second, which judges only the final result.

### Evaluations of a refined candidate

The check scores the original and refined candidates. The algorithm scores the winner again. Reuse one evaluator configuration so all three requests share a cache, counters and allowance in the same scope. [Share the executor](./configurations#sharing-executors) to retain them across cycle turns.

Run this example in an async method with implicit system usings and a `cancellationToken`.

<<< ../../../test/HeuristicLib.Tests.Docs/Extending/SharedCacheDocumentationSpecs.cs#shared-cache-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Extending/SharedCacheDocumentationSpecs.cs#shared-cache{csharp}

Four distinct inputs generate **12 requests** (four before refinement, four after and four from the algorithm). In this example the shared cache sends **four** to the problem. Separate caches would send eight.

`CountingCandidates` targets the existing cache for requests or the inner evaluator for misses. See [counter placement](../execution/observability-and-analysis#count-time-and-observe-an-operator) and [concurrent caching](/extend/writing-compositions#a-concurrent-cache-wrapper).

To isolate refinement costs, give the check its own evaluator and count only that instance.

All callers of the same `LimitEvaluator` executor draw from one allowance. Concurrent calls may exceed it because checking and incrementing are separate steps.

Candidates beyond the limit receive the worst value of every objective. A weighted sum ranks these values best when all of its nonzero weights are negative. Set `FallbackObjectiveVector` in that case.

```csharp
problemEvaluator.Cached(keySelector).LimitEvaluations(100_000) // cache hits consume budget
problemEvaluator.LimitEvaluations(100_000).Cached(keySelector) // cache hits do not consume budget
```

<CacheLimitOrder>

A hit returns at the cache. Only wrappers outside it see the request.

</CacheLimitOrder>

An outer limit charges every request. An inner limit charges only misses. After exhaustion, the outer cache stores the limiter’s fallback score.

### Refinement evaluation

`RefinementEvaluator` scores refined copies but returns those scores for the original candidates.

```csharp
var evaluator = RefinementEvaluator.Create(parameterFitting);
var sharedEvaluator = RefinementEvaluator.Create(parameterFitting, algorithm.Evaluator);
var fluentEvaluator = algorithm.Evaluator.AppliedAfterRefinement(parameterFitting);
```

This is **Baldwinian** refinement. For **Lamarckian** refinement, configure the algorithm’s refiner so the refined candidate survives. Whitley et al. (1994) compare the two.

`RefinementEvaluator` compares nothing and evaluates once. Give it the algorithm's evaluator configuration to share that evaluator's executor, as [above](#evaluations-of-a-refined-candidate) explains.

## Transformed operators

`TransformWith` always runs a mutator or a refiner on the complete result of a creator, crossover, mutator or refiner. With a mutator it returns a `MutatedOperator`, with a refiner a `RefinedOperator`. The role stays that of the first operator, so a mutated crossover is still a crossover.

```csharp
var creator = baseCreator.TransformWith(repair);
var crossover = RefinedOperator.Create(baseCrossover, repair);
var mutator = baseMutator.TransformWith(repair);
```

Use it for a repair that belongs to one operator. The refiner slot of an algorithm refines every offspring instead, including those that no mutation changed. For several steps, pass a pipeline, as in `baseCrossover.TransformWith(repair.Then(simplification))`.

To run several mutators or several refiners in sequence, prefer [`Then`](#sequential-composition), which keeps all steps in one list. `TransformWith` gives the same kind of result with one level of nesting for each step.

The transformation runs once for every outer call, even when it changes nothing. A mutator at a rate or a weighted choice may be supplied deliberately, but users should normally read transformed composition as unconditional postprocessing.

Transformed composition does not require the transformation to preserve cardinality. The owning algorithm remains responsible for accepting the resulting batch shape.

[Validation](./invariants-and-validation#operator-invariants) accepts a source that leaves the search space when the transformation behind it is a repair.

## Use an operator in another role

A mutator and a refiner have the same inputs and outputs but a different purpose, so their slots do not accept each other. Convert explicitly:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorCompositionDocumentationSpecs.cs#conversion{csharp}

- `mutator.AsRefiner()` and `refiner.AsMutator()` change only the role. Converting back gives the same results.
- `creator.AsMutator()` ignores the parent and creates a new candidate in its place.
- `crossover.AsMutator(partnerCreator)` crosses each candidate, always as the first parent, with a new partner in every call.
- `selector.AsReplacer(previousPopulationCompetes)` lets a selector choose the survivors, from the offspring alone or together with the previous population. `BestSelector` then equals `CommaSelectionReplacer` or `PlusSelectionReplacer`. A tournament can keep the same member several times.

## Terminator composition

`AnyTerminator` stops when any child terminator stops. `AllTerminator` stops when every child terminator stops.

Use the static factories when the resulting composition type should be prominent. Use `Or(...)` and `And(...)` when the composition reads more clearly from its first condition.

```csharp
var any = AnyTerminator.Create(iterationTerminator, targetTerminator);
var fluentAny = iterationTerminator.Or(targetTerminator);

var all = AllTerminator.Create(iterationTerminator, targetTerminator);
var fluentAll = iterationTerminator.And(targetTerminator);
```

Terminator checks may update execution data, such as the best quality seen so far. `AllTerminator` therefore checks every child on each state, even after one of them declines to stop. `AnyTerminator` checks its children in order and ends at the first one that stops.

For an empty child collection, `AnyTerminator` returns false and `AllTerminator` returns true.

See [Termination](/reference/glossary#termination) for algorithm-owned termination and external early stopping.

## Specialized wrappers

Some compositions express a role specific policy rather than a general choose one or pipeline pattern.

1. `PredefinedCandidatesCreator` emits configured candidates before delegating remaining requests to a fallback creator.
2. Evaluator wrappers provide caching, repeated evaluation, evaluation limits and quality relative to a best known value. These policies rely on objective vectors remaining aligned with their input candidates.
3. Selector wrappers provide policies such as elite inclusion, avoiding parent pairs with equal objective vectors, putting the better parent first and selecting on one objective of several.
4. `GenderSpecificSelector` requests half of the candidates from its female selector and half from its male selector, then returns consecutive female and male pairs.
5. Domain specific operators may provide narrower composition, such as selecting among symbolic expression tree mutations.

Specialized selector compositions also provide static and fluent construction:

```csharp
var predefinedCreator = PredefinedCandidatesCreator.Create(predefinedCandidates, fallbackCreator);
var fluentPredefinedCreator = fallbackCreator.SeededWith(predefinedCandidates);

var eliteSelector = EliteSelector.Create(selector, elites: 2);
var fluentEliteSelector = selector.CombinedWithElites(elites: 2);
var fivePercentElites = selector.CombinedWithElites(elites: 0.05);

var pairedSelector = GenderSpecificSelector.Create(femaleSelector, maleSelector);
var fluentPairedSelector = femaleSelector.PairWith(maleSelector);

var distinctParentPairsSelector = DistinctParentPairsSelector.Create(selector, maximumAttempts: 10);
var fluentDistinctParentPairsSelector = selector.DistinctParentPairs(maximumAttempts: 10);

var objectiveSelector = ObjectiveProjectingSelector.Create(selector, objective: 1);
var fluentObjectiveSelector = selector.OnObjective(1);
```

Each of these follows its own rule for the candidates it returns:

- `PredefinedCandidatesCreator` returns its configured candidates in order across successive calls and asks the fallback creator only for the remaining places. Each executor returns each predefined candidate at most once.
- `EliteSelector` takes up to `elites` best candidates and asks its selector only for the remaining count. A fraction is a share of the requested count, not of the population, and is rounded up. When the elites fill the request, the selector is not called and consumes no random draws.
- `GenderSpecificSelector` returns female 0, male 0, female 1, male 1 and so on. For an odd requested count, the female selector supplies the last candidate.
- For requests of complete parent pairs, `DistinctParentPairsSelector` asks its child selector up to `maximumAttempts` times. It keeps pairs whose objective vectors differ and fills any remaining places with equal-vector pairs from the last attempt. A limit of zero or less asks once, like one.
- `ObjectiveProjectingSelector` runs its selector on one objective of the problem, in that objective's direction, and returns the selected candidates with their complete objective vectors. A selector that needs a single objective, such as `ProportionalSelector`, then serves a problem with several objectives. Validation rejects an index of an objective the problem does not have. Its selector must not be written for a specific search space or problem type, because it runs on a single-objective view of the problem. The selector must return the population members it receives: a member it builds itself is rejected when it is selected.

### Combined selectors

A selector fills a whole request, and its candidates form parent pairs. Three compositions combine several selectors without breaking pairs:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorCompositionDocumentationSpecs.cs#selectors{csharp}

- `MixedSelector` calls each selector with its share of the pairs. With 200 parents and a share of 0.3, exactly 60 come from the second selector. The division is rounded at random by at most one pair, so small requests keep the shares on average. When a selector returns fewer candidates than requested, as `BestSelector` can, the others are called again for the rest and may return the same members. `MixedWith` on a mixed selector adds to its list, and the selectors already there divide the rest as before. `a.MixedWith(b, 0.5).MixedWith(c, 0.2)` gives `a` and `b` 0.4 each.
- `PreselectingSelector`, through `Among`, selects from the picks of another selector. A random selection among the best fifth is truncation selection. The pool size is a count or a share of the population.
- `GenderSpecificSelector`, through `PairWith`, takes the first parent of each pair from one selector and the second from another.

For another selector in each call, use `CycleWith` or `ChoosePerInvocationOperator`.

## Budgets on operator work

Budget wrappers stop the algorithm after a yielded state reaches the work limit. A batch can overshoot. Even a nonpositive limit allows the first state.

```csharp
var calls = algorithm.LimitedToInvocations(algorithm.Mutator, 1_000);
var candidates = algorithm.LimitedToCandidates(algorithm.Evaluator, 100_000);
var seconds = algorithm.LimitedToDuration(algorithm.Evaluator, TimeSpan.FromSeconds(10));
```

- `LimitedToInvocations` counts successful calls.
- `LimitedToCandidates` counts evaluator inputs or candidates returned by other operators. Terminators and interceptors report no candidate work, so executor construction rejects them.
- Duration budgets use the run’s time provider and include failed calls.

Select an operator in the algorithm by reference. For multiple operations, use a variable typed for the desired operation. A [shared evaluator](#evaluations-of-a-refined-candidate) also counts work inside improvement checks.

Counting and timing wrappers draw no random numbers and return the child's results unchanged. Counting, and a budget that never stops the run, therefore leave a seeded run unchanged.

Pass a placement to combine work from several operators in one budget. It receives the algorithm and the budget's counter or duration, places the wrappers, and returns the algorithm to limit:

```csharp
var combined = algorithm.LimitedToCount(1_000, (ga, calls) => ga.Substitute(
    ga.Mutator.Invocations.Counting(calls),
    ga.Crossover.Invocations.Counting(calls)));
var timed = algorithm.LimitedToDuration(TimeSpan.FromSeconds(10), (ga, time) => ga.Substitute(
    ga.Mutator.Invocations.Timing(time),
    ga.Crossover.Invocations.Timing(time)));
```

Placement happens immediately. Each `Counting` or `Timing` adds a wrapper, so duplicate targets count twice. Use `ga.Evaluator.Invocations.CountingCandidates(calls)` for candidate counts. Durations sum nested and overlapping calls.

A budget resets its counter or duration on each construction, including cycle turns. Place `Invocations.Counting(counter)` outside to span the run. [A terminator](../execution/observability-and-analysis#share-accounting-with-a-terminator) can stop on that counter.

::: details Exclude observer time
Apply `Substitute` first, then time the original operator by reference, inside the observer. Timing the observed wrapper or applying the budget first includes observer time. For subsequent analysis, select targets from the [budgeted configuration](./configurations#substituting-for-one-run).
:::

A budget holds a copy of the algorithm, so a separate run of the original algorithm neither counts against the budget nor shares its executors. A budget built by hand takes the algorithm with a wrapper already placed:

```csharp
var constructed = new OperatorCountBudgetAlgorithm<RealVector, PopulationState<RealVector>>(
    algorithm.Counting(algorithm.Mutator, out var mutations), mutations, 1_000);
```

`OperatorDurationBudgetAlgorithm<TCandidate, TSearchState>` likewise takes the algorithm, the `Duration` its wrappers add to, and the limit.

## Observation and inspection boundaries

Source counters, durations, analyzers and `Observing`, placed with `Substitute`, add `CountedOperator`, `TimedOperator` or `ObservedOperator` wrappers around the configurations they select.

Measure the `MutatedOperator` around a crossover to include mutation, or its child crossover to exclude it. Name a child with `mutator.Named("exploration")` for easy selection.

See [Analysis of algorithm runs](/guide/execution/observability-and-analysis) for observation, counter, duration and selection APIs, and [Select by name](/guide/execution/observability-and-analysis#select-by-name) for named boundaries.

## Adaptable parameters

An adaptation changes a parameter for the whole run by feedback. To let every candidate carry its own step sizes instead, see [self-adaptation](/examples/self-adaptation).

<<< ../../../test/HeuristicLib.Tests.Docs/Extending/AdaptationDocumentationSpecs.cs#adaptation-wiring{csharp}

`GaussianMutator.MutationStrength` remains the configured base value. Its optional `MutationStrengthAdaptation` child is an `IConfigurationNode<IAdaptation>`: the executor resolves it and calls `Apply(baseValue)` once per mutation invocation. `ScaleAdaptation` starts with factor 1 and `OffsetAdaptation` with offset 0. A rule writes their runtime objects through the settable `Factor` and `Offset` properties.

The strategy’s 1/5 success rule (Rechenberg, 1973) updates the factor of the `ScaleAdaptation` in its `MutationStrengthAdaptation` slot. Use the same instance in that slot and in the mutators that read it. Leave the strategy’s slot unset to disable adaptation. Wrappers need no forwarding. Multiple mutators can use different base values. Custom nodes can implement `IConfigurationNode<IAdaptation>`.

Each scope resolves one adaptation per reference. Across cycle turns, [share](./configurations#sharing-executors) the adaptation whenever you share its mutator. Otherwise the strategy writes a fresh instance while the mutator reads the old one. Resolution cannot detect this mismatch.

## Retry failed calls

`Retry(3)` allows three attempts total. Only a directly thrown `RetryableOperationException` triggers a retry. Each attempt reuses the child and arguments with a separate random fork. State changes and observations persist after failure.

## Randomness and executors

Compositions fork random streams by child position or part. Equal children get separate draws. Reordering children can therefore change results with the same seed. Built-in terminators and interceptors draw nothing.

Child configurations resolve when each composition executor is built, and each construction has independent private fields. [Sharing](/guide/fundamentals/configurations#sharing-executors) keeps one executor across child scopes.

See [Reproducible randomness](/guide/execution/randomness) and [Algorithm runs](/guide/execution/running-algorithms) for the underlying models.

## Next steps

- [Validation and invariants](/guide/fundamentals/invariants-and-validation) continues the guide with what a run checks before it starts.
- [Write a composition](/extend/writing-compositions) when no built-in composition expresses the policy you need.
- [Write wrappers](/extend/writing-wrappers) places runtime policies around the executors of selected operators and algorithms.
- [Configurations](/guide/fundamentals/configurations#sharing-executors) explains how `Sharing` keeps an executor, such as a cache, across child scopes.

## References

- Rechenberg, I. (1973). Evolutionsstrategie: Optimierung technischer Systeme nach Prinzipien der biologischen Evolution. Frommann-Holzboog.
- Whitley, D., Gordon, V. S. and Mathias, K. (1994). [Lamarckian evolution, the Baldwin effect and function optimization](https://doi.org/10.1007/3-540-58484-6_245). Parallel Problem Solving from Nature – PPSN III, 5–15.
