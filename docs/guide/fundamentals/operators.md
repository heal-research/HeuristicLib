# Operators

Operators are focused search steps that algorithms combine. Most users configure built-in operators. You only need to create one when your representation or domain has a useful move that the library does not provide.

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
    new AlphaBetaBlendCrossover { Alpha = 0.7 },
    new GaussianMutator(mutationRate: 0.2, mutationStrength: 0.15),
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

- Real vectors use numerical crossover and mutation.
- Integer vectors need changes that preserve integral values and bounds.
- Boolean vectors use bit based variation: `RandomBoolVectorCreator`, `BitUniformCrossover` and `BitFlipMutator`. Use `BitSwapMutator` instead of `BitFlipMutator` over `FixedCardinalityBoolVectorSearchSpace`, since a single flip changes the number of set bits and leaves that space.
- Permutations need order aware operators that preserve every element exactly once.

Then consider how useful solutions differ from nearby solutions. Small Gaussian changes suit local refinement in continuous spaces. Swap or inversion mutation can preserve useful subsequences in routes. Tournament pressure affects how quickly a population concentrates around good candidates.

Change one policy at a time when comparing configurations and repeat each configuration across seeds.

## Call an operator directly

Operators can also be useful outside a complete algorithm. Direct calls are helpful in tests and when assembling a custom workflow. Resolve the operator with the problem it should use and pass an explicit random source when calling the executor.

A selection executor takes `Select(population, count, random)`. A replacement executor takes `Replace(previousPopulation, offspringPopulation, count, random)`. Both use the objective of their bound problem. Static selector and replacer helpers that take an objective can be called directly with that objective.

### Vector and permutation variation

`SinglePositionBitFlipMutator` flips exactly one bit of a nonempty `BoolVector`. `BitFlipMutator` instead makes an independent probability decision for each bit, so it may flip none or several. Neither preserves fixed cardinality.

For real vectors, `DiscreteCrossover` chooses a parent independently at each coordinate. Its static `Cross(parents, random)` accepts at least two parents of equal length. `LocalCrossover.Cross(parent1, parent2, random)` draws an independent convex weight at each coordinate and keeps the result between the two parental values. Local crossover requires finite parent values.

`UniformOnePositionMutator` in the real vector namespace resamples one coordinate within a `BoundedRealVectorSearchSpace`. Bounds must be finite and ordered and the parent must belong to the space. Bounds may be scalar or have one value per coordinate. Sampling may return the original value. The integer vector namespace has its own `UniformOnePositionMutator`, so qualify the name when importing both namespaces.

```csharp
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Random;

var random = RandomNumberGenerator.Create(42);
var space = new BoundedRealVectorSearchSpace(3, -10, 10);
var child = LocalCrossover.Cross([-2, 4, 6], [3, 1, -5], random);
var mutant = UniformOnePositionMutator.Mutate(child, random, space);
```

`InsertionMutator` moves one permutation element to a sampled final position while keeping the other elements in order. The two sampled positions may coincide. Empty and singleton permutations are returned unchanged. Single position bit mutation and real uniform mutation also return empty candidates unchanged. All these operations preserve their parent objects.

## Next steps

- [Algorithms](/guide/fundamentals/algorithms) continues the guide and shows how algorithms run operators.
- [Use operator recommendations](/guide/fundamentals/algorithms#use-operator-recommendations)
- [Compose several operators](/guide/fundamentals/operator-composition)
- [Operators by encoding](/reference/operators) lists every built-in operator
- [Write an operator](/extend/writing-operators)
