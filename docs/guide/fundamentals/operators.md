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

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorDocumentationSpecs.cs#genetic-algorithm-operators{csharp}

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

`TournamentSize` takes a count or a share. The integer `3` draws three participants. The real number `0.1` draws ten percent of the population, rounded up. A share raises the pressure as the population grows: `0.1` draws 5 participants from 50 candidates and 100 from 1000. Use a count to keep the pressure when you vary the population size.

Change one policy at a time when comparing configurations and repeat each configuration across seeds.

## Moves

A mutator returns a changed candidate. A **move** is the change itself, such as "reverse the stops 3 to 7". `InversionMove`, `SwapMove` and `TranslocationMove` are moves for permutations, and `BitFlipMove` is one for Boolean vectors. `move.Apply(candidate)` returns the changed candidate.

Naming the change makes two things possible:

- **List all of them.** `InversionNeighborhood` lists every segment reversal of a route, so a local search can tell that none of them helps. `InversionMutator` draws one at random.
- **Score them faster.** Reversing a segment of a route changes two of its connections. With symmetric distances, `TravelingSalesmanProblem` adds up those two instead of the whole trip.

A genetic algorithm needs only a mutator:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/MoveDocumentationSpecs.cs#move-mutator{csharp}

A **neighborhood** fills the slot of a local search such as the hill climber. Every mutator becomes one when you say how many neighbors to draw, as in `new ScrambleMutator().Sampled(200)`.

[Search with moves](../algorithms/hill-climber#search-with-moves) shows a hill climber that uses both, and [Write a move](/extend/writing-moves) adds one of your own.

## Choose the positions an operator changes

Most vector mutators and the uniform arithmetic crossovers take a `Positions` setting. An integer is an exact count of positions, chosen uniformly without repetition, and a count above the vector length changes every position. A fraction is a per-position probability: each position changes independently with that probability, so `1.0` means all positions and `0.05` changes one position in twenty on average. `1` and `1.0` are therefore different settings.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorDocumentationSpecs.cs#positions{csharp}

<script setup>
import PositionChoice from "../../.vitepress/theme/figures/PositionChoice.vue";
</script>

<PositionChoice>

These are illustrative selections for three children sent to the mutator. A check marks a selected position. Resampling can still return the original value.

</PositionChoice>

`UniformMutator` and `NonUniformMutator` change one position by default. `PolynomialMutator`, `BitFlipMutator` and `BreederGeneticAlgorithmMutator` also accept no value, which is their default. They then select each position with a probability that depends on the length, such as `1 / length` for `BitFlipMutator`. A fraction below one can select no position at all, and no operator then forces a change.

::: details Values outside the usual range
They are interpreted, not rejected. A negative count changes no position. A fraction below zero or `NaN` changes no position either, and a fraction above one changes all of them.
:::

## Put the better parent first {#parent-order}

Algorithms pair consecutive selections and do not sort them. `BlendAlphaBetaCrossover`, `HeuristicCrossover` and their rounded variants expect the better candidate first. Use `OrderedParentPairs()` to enforce that order:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorDocumentationSpecs.cs#ordered-parents{csharp}

The selector ranks by the objective's total order or by Pareto dominance. Ties, incomparable pairs and an unpaired final candidate keep their order. Combine it with `DistinctParentPairs` to resample pairs with equal objective vectors.

## Reduce the mutation over time

`NonUniformMutator` moves toward a random bound with decreasing strength. After `MaximumIterations` it stops changing candidates, so match that value to the length of the run. It advances once per batch it mutates. In a `GeneticAlgorithm` that is at most once per generation, while offspring selection can mutate several batches per generation. Candidates of one batch share the same strength.

A custom loop can pass the iteration itself:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorDocumentationSpecs.cs#non-uniform-mutation{csharp}

To let the search choose its own mutation strength instead, see [self-adaptation](/examples/self-adaptation).

## Call an operator directly

Most operators offer a static method that takes everything it reads as an argument. Use it in tests and custom loops:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorDocumentationSpecs.cs#call-operator{csharp}

An operator configuration can also be resolved against a problem. The executor then reads the search space and the objective from that problem, as it does in a run:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/OperatorDocumentationSpecs.cs#resolve-operator{csharp}

Both forms take the random source as an argument. Give each call [a fork of its own](/guide/execution/randomness#when-to-fork).

::: details Limits of direct calls
A run first checks that its operators fit the search space. A static call skips that check. Resolving an operator checks its settings and whether it supports the type of the search space, but not its [invariants](/guide/fundamentals/invariants-and-validation#operator-invariants). Neither form verifies the candidates you pass, so supply candidates inside the search space.

- **Real bounds.** `UniformDistributedCreator`, `UniformMutator`, `NonUniformMutator`, `PolynomialMutator`, `BreederGeneticAlgorithmMutator`, the blend crossovers and `HeuristicCrossover` need finite, ordered bounds.
- **Blend factors.** Results are clamped to the bounds. A negative factor narrows the interval, an infinite one reaches the bound and `NaN` adds no extension.
- **Parents.** Supply parents of equal length. Not every crossover checks it. `ToParents(objective)` pairs evaluated candidates with the better one first.
- **Short permutations.** Permutations too short for an operator come back unchanged, such as a single element for `InsertionMutator` or a pair for `Swap3Mutator`. `InsertionMutator` can also draw the position the element already has.

:::

## Next steps

- [Algorithms](/guide/fundamentals/algorithms) continues the guide and shows how algorithms run operators.
- [Use operator recommendations](/guide/fundamentals/algorithms#use-operator-recommendations)
- [Compose several operators](/guide/fundamentals/operator-composition)
- [Operators by representation](/reference/operators) lists every built-in operator
- [Write an operator](/extend/writing-operators)
