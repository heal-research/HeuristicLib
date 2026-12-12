# Operators

Choose operators to control individual decisions in a search. A selector chooses parents, a crossover combines them and a mutator changes the offspring. The [operator catalog](/reference/operators) tells you which implementations accept your candidate type.

[Try the operator playground](../operator-playground) to compare two mutations on the same route.

## Common operator roles

| Role        | Input and output                         | Purpose                                    |
| ----------- | ---------------------------------------- | ------------------------------------------ |
| Creator     | Search space to candidate                | Build an initial solution                  |
| Evaluator   | Candidate to objective vector            | Measure solution quality                   |
| Selector    | Population to selected candidates        | Choose candidates for the next step        |
| Crossover   | Parent candidates to offspring           | Recombine information                      |
| Mutator     | Candidate to changed candidate           | Introduce local variation                  |
| Replacer    | Current and new candidates to population | Decide what survives                       |
| Refiner     | Candidate to improved candidate          | Improve a candidate after variation        |
| Interceptor | Search state to search state             | Transform a state before it is yielded     |
| Terminator  | Search state to stop decision            | Decide whether the run stops after a state |

## A genetic algorithm step

A typical generation selects parents, crosses them, mutates offspring, evaluates the new candidates and replaces part of the population. The algorithm controls that sequence. Operators provide each policy.

```csharp
var algorithm = GeneticAlgorithm.Create(
    new UniformDistributedCreator(),
    new UniformArithmeticCrossover { Alpha = 0.7 },
    new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
    selector: TournamentSelector.For(problem, tournamentSize: 2),
    populationSize: 50,
    maximumGenerations: 100,
    mutationRate: 0.2);
```

## Terminator ownership

A terminator can be owned in two places, and the owner decides what stopping means.

- **Algorithm owned.** An iterative algorithm's `Terminator` setting is part of its own configuration. The algorithm checks it after each step, once the interceptor has transformed the new state, and yields that state before it stops.
- **External.** `algorithm.TerminatedBy(terminator)` wraps any algorithm in a new configuration that checks the terminator after every state the inner algorithm yields. Use it to impose the same stopping rule on algorithms that expose different settings, or on an algorithm with no terminator setting at all.

Both forms yield the state that satisfied the terminator, so the final state is the one that met the criterion. The two placements receive different random streams. See [Streams that algorithms pass to operators](/guide/execution/randomness#streams-that-algorithms-pass-to-operators). The built-in terminators draw nothing and behave identically in both.

An interceptor is always algorithm owned. It transforms each new state before the state is yielded, observed or checked by a terminator. Use analyzers for read-only inspection instead.

## Choose compatible operators

Start with the candidate representation:

- Real vectors use numerical crossover and mutation. For example, [`GaussianMutator`](/reference/operators#entry-real-vectors-gaussianmutator) adds normally distributed noise to selected positions.
- Integer vectors need changes that preserve integral values and bounds.
- Boolean vectors use bit based variation: `RandomBoolVectorCreator`, `BitUniformCrossover` and `BitFlipMutator`. Use `BitSwapMutator` instead of `BitFlipMutator` over `FixedCardinalityBoolVectorSearchSpace`, since a single flip changes the number of set bits and leaves that space.
- Permutations need operators that preserve each element exactly once. [`SwapMutator`](/reference/operators#entry-permutations-swapmutator) exchanges two positions.

Then consider how useful solutions differ from nearby solutions. Small Gaussian changes suit local refinement in continuous spaces. Swap or inversion mutation can preserve useful subsequences in routes. Tournament pressure affects how quickly a population concentrates around good candidates.

Change one policy at a time when comparing configurations and repeat each configuration across seeds.

## Choose the positions an operator changes

Vector mutators that change individual positions, and the uniform arithmetic crossovers, take a `Positions` setting. An integer is an exact count of positions, chosen uniformly without repetition, and a count above the vector length changes every position. A fraction is a per-position probability: each position changes independently with that probability, so `1.0` means all positions and `0.05` changes one position in twenty on average. `1` and `1.0` are therefore different settings.

```csharp
var onePosition = new UniformMutator { Positions = 1 };
var fivePercent = new UniformMutator { Positions = 0.05 };
var allPositions = new UniformMutator { Positions = 1.0 };
```

Values outside the usual range are interpreted, not rejected: a negative count changes no position and a count above the length changes all of them. A fraction below zero or `NaN` changes no position, and a fraction above one changes all of them, like other probability settings. `PolynomialMutator`, `BitFlipMutator` and `BreederGeneticAlgorithmMutator` also accept no value, which selects each position with the probability their documentation states, such as `1 / length` for `BitFlipMutator`. A fraction may select no position, and no operator then forces a change.

## Call an operator directly

Operators can also be useful outside a complete algorithm. Direct calls are helpful in tests and when assembling a custom workflow. Resolve the operator with the problem it should use and pass an explicit random source when calling the executor.

A selection executor takes `Select(population, count, random)`. A replacement executor takes `Replace(previousPopulation, offspringPopulation, count, random)`. Both use the objective of their bound problem. Static selector and replacer helpers that take an objective can be called directly with that objective.

### Vector and permutation variation

<script setup>
import PositionChoice from "../../.vitepress/theme/figures/PositionChoice.vue";
</script>

<PositionChoice>

These are illustrative selections for three children sent to the mutator. A check marks a selected position. Resampling can still return the original value.

</PositionChoice>

`BitFlipMutator` flips the bits at its `Positions`. With `Positions = 1` it flips exactly one bit of a nonempty `BoolVector`. Without a setting it flips each bit with probability `1 / length`, so it may flip none or several. It does not preserve fixed cardinality.

For real vectors, `DiscreteCrossover` chooses a parent independently at each coordinate. Its static `Cross(parents, random)` accepts at least two parents of equal length. `LocalCrossover.Cross(parent1, parent2, random)` draws an independent convex weight at each coordinate and keeps the result between the two parental values. Local crossover requires finite parent values.

`UniformMutator` in the real vector namespace resamples its `Positions`, one by default, within a `BoundedRealVectorSearchSpace`. Bounds must be finite and ordered and the parent must belong to the space. Bounds may be scalar or have one value per coordinate. Sampling may return the original value. The integer vector namespace has its own `UniformMutator`, so qualify the name when importing both namespaces.

```csharp
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Random;

var random = RandomNumberGenerator.Create(42);
var space = new BoundedRealVectorSearchSpace(3, -10, 10);
var child = LocalCrossover.Cross([-2, 4, 6], [3, 1, -5], random);
var mutant = UniformMutator.Mutate(child, random, space, positions: 1);
```

`InsertionMutator` moves one permutation element to a sampled final position while keeping the other elements in order. The two sampled positions may coincide. Empty and singleton permutations are returned unchanged. Bit flip and real uniform mutation also return empty candidates unchanged. All these operations preserve their parent objects.

`NPointCrossover` alternates between binary parents at distinct cut positions between elements, so a child starts with the first element of the first parent. Set `NumberOfPoints`, which defaults to two. A count of at least the length minus one switches parents at every element after the first. Parents must have equal lengths, and empty parents give an empty child.

### Real blend and scheduled mutation

`BlendAlphaCrossover` samples an expanded parental interval at each coordinate. `BlendAlphaBetaCrossover` expands farther beyond the better parent using `Alpha` and beyond the worse parent using `Beta`. It expects `Parent1` to be the better parent. `HeuristicCrossover` uses the same parent ordering and extrapolates from the worse parent toward the better one with one random factor for the whole vector. These operators do not evaluate or sort parents. [Parent order](#parent-order) shows how to supply the order.

`UniformArithmeticCrossover` computes the fixed weighted average `Alpha * Parent1 + (1 - Alpha) * Parent2` at its `Positions`, every position by default, and copies `Parent1` elsewhere. It is different from the sampled `BlendAlphaBetaCrossover`. `RandomConvexCrossover` draws one convex weight shared by all coordinates, while `LocalCrossover` draws a new weight for each coordinate.

Blend and heuristic crossover take a bounded search space and clamp their results. Parents and bounds must be finite and parents must lie within bounds. Heuristic parental differences must also be representable as finite doubles. Blend factors outside their usual range still apply: a negative factor narrows the interval, an infinite factor or an overflowing extension reaches the bound, and `NaN` adds no extension. Operators assume candidates satisfy the search space and declared input contracts. Direct calls with invalid candidates have no validation guarantee. Independent bounds parameters are validated before drawing randomness.

`GaussianMutator` adds normal noise with standard deviation `MutationStrength` to its `Positions`, then clamps to bounds. `PolynomialMutator` applies bounded polynomial mutation with distribution index `Eta`, whose distribution accounts for the distance to the bounds. Without a `Positions` setting it changes each position with probability `min(0.5, 1 / length)`.

`BreederGeneticAlgorithmMutator` moves each selected position up or down, with equal probability, by `SearchIntervalFactor` times the width of its bounds times a random fraction. The fraction is a sum of the powers of two from `1` down to `2^-15`, each included with probability `1/16`, so small steps are far more likely than large ones. Every selected position draws its own fraction. Without a `Positions` setting it changes each position with probability `1 / length`. It requires finite bounds and clamps its result.

`NonUniformMutator` moves its `Positions`, one by default, toward a randomly selected bound. Its mutation strength decreases with progress. Each executor starts at iteration zero and advances once after each successful nonempty batch. Candidates in one batch share the same progress. Empty batches and failed calls leave progress at its current iteration. After `MaximumIterations` batches, mutation returns candidates unchanged. Child scopes that share the executor retain its progress. Independent executors start separate schedules.

```csharp
var mutation = new NonUniformMutator(maximumIterations: 100)
{
    IterationDependency = 2
};

// For a custom loop whose iteration does not correspond to one mutation batch.
var changed = NonUniformMutator.Mutate(
    candidate, random, space,
    currentIteration: 50, maximumIterations: 100, positions: 1, iterationDependency: 2);
```

The schedule uses fractional progress. At the final iteration mutation stops even when `IterationDependency` is zero, and a `MaximumIterations` of zero or less starts with the schedule complete. Bounds must be finite and ordered and input candidates must belong to the search space.

### Parent order

Algorithms pair the selected candidates in order, the first with the second, the third with the fourth and so on, and pass each pair to the crossover as `Parent1` and `Parent2`. The order carries no meaning unless an operator documents otherwise. `BlendAlphaBetaCrossover`, `HeuristicCrossover`, `RoundedBlendAlphaBetaCrossover` and `RoundedHeuristicCrossover` treat `Parent1` as the better parent. Wrap the selector with `OrderedParentPairs()` to put the better candidate of each pair first:

```csharp
var algorithm = GeneticAlgorithm.Create(
    new UniformDistributedCreator(),
    new BlendAlphaBetaCrossover { Alpha = 0.75, Beta = 0.25 },
    new UniformMutator(),
    selector: TournamentSelector.For(problem, tournamentSize: 2).OrderedParentPairs());
```

`OrderedParentPairsSelector` compares each pair with the objective's total order. Without one, as in a multi-objective problem, a candidate counts as better only when it Pareto-dominates the other. Equal or mutually nondominated pairs keep their selected order, and an unpaired last candidate stays last. When you pair parents by hand, `ToParents(objective)` applies the same order. It composes with `DistinctParentPairs`, which asks its selector again when the two parents of a pair have equal objective vectors.

### Additional permutation operators

| Operator                      | Behavior                                                                                   |
| ----------------------------- | ------------------------------------------------------------------------------------------ |
| CyclicCrossover               | Alternates the parent contributing each cycle.                                             |
| CyclicCrossover2              | Takes one randomly selected cycle from the first parent and the rest from the second.      |
| PartiallyMatchedCrossover     | Copies a segment through value swaps that preserve uniqueness.                             |
| OrderBasedCrossover           | Transfers the relative order of a selected subset of values.                               |
| OrderCrossover2               | Keeps a segment from the first parent and fills gaps in the second parent's linear order.  |
| PositionBasedCrossover        | Keeps sampled positions from the second parent and fills gaps in the first parent's order. |
| UniformLikeCrossover          | Chooses available parental values by position and randomly fills unresolved positions.     |
| CosaCrossover                 | Reverses a circular segment to insert a successor edge from the second parent.             |
| MaximalPreservativeCrossover  | Retains a circular segment and extends it using unused parental successors.                |
| ScrambleMutator               | Shuffles an inclusive random segment.                                                      |
| Swap3Mutator                  | Rotates values at three distinct positions.                                                |
| TranslocationMutator          | Moves an inclusive segment within the remaining sequence.                                  |
| TranslocationInversionMutator | Reverses the segment before moving it.                                                     |

All permutation crossovers require equal parent lengths. Empty and singleton inputs return unchanged. `Swap3Mutator` also leaves length two unchanged and `MaximalPreservativeCrossover` leaves lengths below four unchanged. Inversion, scramble, translocation and `OrderCrossover2` draw the segment ends as two distinct positions, uniform over all pairs, and `SwapMutator` draws its two positions the same way. Scramble uses Fisher Yates. Swap3 and partially matched crossover use bounded sampling without rejection. Translocation permits insertion at the end of the remaining sequence.

## Next steps

- [Algorithms](/guide/fundamentals/algorithms) continues the guide and shows how algorithms run operators.
- [Use operator recommendations](/guide/fundamentals/algorithms#use-operator-recommendations)
- [Compose several operators](/guide/fundamentals/operator-composition)
- [Operators by encoding](/reference/operators) lists every built-in operator
- [Write an operator](/extend/writing-operators)
