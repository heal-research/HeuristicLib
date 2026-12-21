# Operators

Choose operators to control individual decisions in a search. A selector chooses parents, a crossover combines them and a mutator changes the offspring. The [operator catalog](/reference/operators) tells you which implementations accept your candidate type. It also names the publication that describes each operator, where there is one.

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
- Boolean vectors use bit based variation: `RandomBoolVectorCreator`, `BitUniformCrossover` and `BitFlipMutator`. None of them keeps the number of set bits. To select a fixed number of items, use `BitSwapMutator` with [a creator of your own](/guide/fundamentals/search-spaces#fixed-cardinality).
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

For tests and custom workflows, resolve the operator against a problem and pass its executor an explicit random source.

`Select(population, count, random)` and `Replace(previousPopulation, offspringPopulation, count, random)` use the bound objective. Static helpers take it explicitly.

### Vector and permutation variation

<script setup>
import PositionChoice from "../../.vitepress/theme/figures/PositionChoice.vue";
</script>

<PositionChoice>

These are illustrative selections for three children sent to the mutator. A check marks a selected position. Resampling can still return the original value.

</PositionChoice>

`BitFlipMutator` flips one bit with `Positions = 1`. The default probability `1 / length` can flip none or several. Neither preserves fixed cardinality.

`DiscreteCrossover.Cross(parents, random)` samples each coordinate from at least two equal-length parents. `LocalCrossover.Cross(parent1, parent2, random)` interpolates independently between finite parental values.

Real `UniformMutator` resamples one position by default, possibly returning the same value. Supply an in-bounds parent and finite, ordered scalar or per-coordinate bounds. Qualify the namespace if importing integer mutation too.

```csharp
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Random;

var random = RandomNumberGenerator.Create(42);
var space = new BoundedRealVectorSearchSpace(3, -10, 10);
var child = LocalCrossover.Cross([-2, 4, 6], [3, 1, -5], random);
var mutant = UniformMutator.Mutate(child, random, space, positions: 1);
```

`InsertionMutator` moves one item, preserving other items’ order. Positions can coincide. Singleton permutations and empty inputs remain unchanged. All operations preserve the parent.

`NPointCrossover` alternates equal-length binary parents at distinct internal cuts, starting with parent one. `NumberOfPoints` defaults to two and saturates at every gap. Empty parents yield an empty child.

### Real blend and scheduled mutation

`BlendAlphaCrossover` expands the interval between parents per coordinate. `BlendAlphaBetaCrossover` uses `Alpha` beyond the better parent and `Beta` beyond the worse. `HeuristicCrossover` extrapolates toward the better parent with one factor per vector. [Order parents](#parent-order) before using the latter two.

`UniformArithmeticCrossover` uses `Alpha * Parent1 + (1 - Alpha) * Parent2` at selected positions (default all), copying `Parent1` elsewhere. `RandomConvexCrossover` samples one weight per vector and `LocalCrossover` one per coordinate.

::: details Bounds and unusual blend factors
Blend and heuristic operators clamp results. Supply finite bounds and valid parents. Heuristic differences must remain finite. Negative factors narrow the interval, infinity or overflow reaches the bound, and `NaN` adds no extension. Independent bounds are validated before sampling. Direct calls need valid candidates.
:::

`GaussianMutator` adds normal noise with standard deviation `MutationStrength` and clamps the result. `PolynomialMutator` uses `Eta` and distance to bounds. Its default position probability is `min(0.5, 1 / length)`.

`BreederGeneticAlgorithmMutator` moves either way with equal probability and clamps to finite bounds. Step size is `SearchIntervalFactor` × range × a fraction sampled independently per position. Each power from 1 to 2^-15 enters the sum with probability 1/16, favoring small steps. Default position probability is `1 / length`.

`NonUniformMutator` moves toward a random bound with decreasing strength, one position by default. Each executor advances from zero once per successful nonempty batch. Candidates in a batch share progress. Sharing the executor preserves the schedule.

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

After `MaximumIterations` batches mutation stops, even for zero `IterationDependency`. Nonpositive limits disable mutation immediately. Supply finite ordered bounds and valid inputs.

### Parent order

Algorithms pair consecutive selections. Blend-alpha-beta and heuristic crossovers, including their rounded variants, expect the better candidate first. Use `OrderedParentPairs()` to enforce that order.

```csharp
var algorithm = GeneticAlgorithm.Create(
    new UniformDistributedCreator(),
    new BlendAlphaBetaCrossover { Alpha = 0.75, Beta = 0.25 },
    new UniformMutator(),
    selector: TournamentSelector.For(problem, tournamentSize: 2).OrderedParentPairs());
```

`OrderedParentPairsSelector` uses the objective’s total order or Pareto dominance. Ties, incomparable pairs and an unpaired final candidate retain their order. `ToParents(objective)` does the same manually. Combine with `DistinctParentPairs` to resample equal objective vectors.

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

Permutation crossover requires equal lengths. Empty and singleton inputs stay unchanged, as do pairs for `Swap3Mutator` and lengths below four for `MaximalPreservativeCrossover`. Inversion, scramble, translocation, `OrderCrossover2` and swap sample distinct positions uniformly. Scramble uses Fisher–Yates. Swap3 and partially matched crossover avoid rejection sampling. Translocation allows insertion at the end.

## Next steps

- [Algorithms](/guide/fundamentals/algorithms) continues the guide and shows how algorithms run operators.
- [Use operator recommendations](/guide/fundamentals/algorithms#use-operator-recommendations)
- [Compose several operators](/guide/fundamentals/operator-composition)
- [Operators by encoding](/reference/operators) lists every built-in operator
- [Write an operator](/extend/writing-operators)
