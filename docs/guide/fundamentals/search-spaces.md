# Search spaces

Choose a representation by asking what a valid answer must contain. A route needs a permutation. A selection of exactly five items needs a Boolean vector with five set bits. The search space expresses those rules for every operator.

## Built-in spaces

| Candidate        | Search space                            | Good fit                                                                        |
| ---------------- | --------------------------------------- | ------------------------------------------------------------------------------- |
| `RealVector`     | `BoundedRealVectorSearchSpace`          | Continuous parameters and numerical optimization                                |
| `IntegerVector`  | `IntegerVectorSearchSpace`              | Counts, choices and bounded discrete parameters                                 |
| `BoolVector`     | `BoolVectorSearchSpace`                 | Feature selection and yes or no decisions                                       |
| `BoolVector`     | `FixedCardinalityBoolVectorSearchSpace` | Selection of exactly _k_ items out of _n_                                       |
| `Permutation`    | `PermutationSearchSpace`                | Orders, tours and assignments without duplicates                                |
| `ExpressionTree` | `ExpressionTreeSearchSpace`             | [Formulas](/guide/domains/symbolic-expressions) with a limited length and depth |

<EncodingGallery>

Compare the shapes of five common candidates. The two Boolean vectors have the same type, but only one space fixes the number of set bits. The dots under the real vector mark each value within the bounds of the Rastrigin space, `-5.12` to `5.12`.

</EncodingGallery>

Choose a representation that makes invalid candidates difficult to express. A permutation is a better model for a tour than an integer vector that needs a duplicate removal rule.

## Define a real vector space

Each space lives in the namespace of its representation, here `HEAL.HeuristicLib.RealVectors`:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SearchSpaceDocumentationSpecs.cs#real-vector-space{csharp}

A one element bound is broadcast across the vector. Use one bound per position when dimensions have different ranges.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SearchSpaceDocumentationSpecs.cs#mixed-bounds-space{csharp}

The constructor rejects a bound that is `NaN` or a minimum above its maximum, so a space always has members. Equal bounds fix a position, and infinite bounds leave it unbounded. `IntegerVectorSearchSpace` applies the same rule to its bounds.

## Search spaces and operators

Creators need the search space to produce valid initial candidates. Some mutation and crossover operators also need it to clamp, repair or scale changes. The run supplies its search space to every operator call, so operators are configured without one:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SearchSpaceDocumentationSpecs.cs#operators-without-a-space{csharp}

Passing a space to `UniformDistributedCreator` pins its bounds to that space instead of the run's.

Choose operators designed for the candidate representation. Real vector crossover has different validity rules from permutation crossover.

::: warning Preserve validity
If a custom operator can leave the search space, repair the candidate in that operator or reject it before evaluation. Do not let invalid values silently reach domain code.
:::

## Select a fixed number of items {#fixed-cardinality}

Use `FixedCardinalityBoolVectorSearchSpace` when a selection must contain exactly _k_ of _n_ items. One Boolean operator is made for it, `BitSwapMutator`, which drops one item and adds another. The other Boolean operators can change the number of items, so a run over this space refuses them.

Write the creator yourself. This one shuffles the item positions and selects the first _k_:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/FixedCardinalityDocumentationSpecs.cs#fixed-cardinality-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/FixedCardinalityDocumentationSpecs.cs#fixed-cardinality-creator{csharp}

A hill climber needs only a creator and a mutator. Here it selects three of eight items for the highest total score:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/FixedCardinalityDocumentationSpecs.cs#fixed-cardinality-run{csharp}

```
Total score: 24
```

`EvolutionStrategy` works the same way, because its crossover is optional. A genetic algorithm needs one. `RandomCrossover` passes on one parent unchanged and so keeps _k_. To combine two parents, [write a crossover](/extend/writing-operators) that keeps _k_.

## Validation and invariants {#invariants-and-validation}

A search space can state what its members satisfy, such as a length, a bound or a number of set elements, and an
operator can declare which of those its output keeps. Creating a run compares the two declarations by default. An
operator that declares it does not keep one of the space's invariants stops the run before it starts. For example,
`BitFlipMutator` is refused over a `FixedCardinalityBoolVectorSearchSpace`, and `BitSwapMutator`, which keeps the
number of set elements, is accepted.

The check compares declarations and does not run operators. An operator that declares nothing about an invariant is
not reported, so the warning above still applies to custom operators. Test what an operator declares with
`OperatorContractVerification.Verify` from `HEAL.HeuristicLib.Operators`.

See [Validation and invariants](/guide/fundamentals/invariants-and-validation) for the contracts, the two checks, how
to opt out with `validate: false`, and how to test that a declared contract actually holds.

## Combine search spaces {#composite-search-spaces}

Some problems decide several things at once, such as the order of jobs and the speed of each one. A **composite** search space combines a built-in space for each decision, and each part keeps the operators of its own space.

::: warning Experimental
Composite search spaces are in the Experimental package, whose API may change between prereleases. Add it with `dotnet add package HEAL.HeuristicLib.Experimental --prerelease`.
:::

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SearchSpaceDocumentationSpecs.cs#composite-imports{csharp}

This problem runs jobs one after another. A higher speed finishes a job sooner and costs more energy. The order and the speeds depend on each other, so they are searched together:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SearchSpaceDocumentationSpecs.cs#composite-problem{csharp}

Combine one operator per part. The result works on whole candidates, so any algorithm accepts it:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/SearchSpaceDocumentationSpecs.cs#composite-algorithm{csharp}

`CombineMutators` changes every part of a candidate. To change only one, use `new SwapMutator().On(component).KeepOthers()`, where `component` is `Part1` of the composite search space type. [Candidate model](/reference/candidate-model#candidates-made-of-parts) explains how operators work on the parts. To give the parts names, use a record of your own as the candidate and implement `ICompositeSearchSpace<TCandidate>` for it, with one `ICandidateComponent` per part.

## Custom search spaces

A custom candidate type usually needs a matching search space. The space should own structural constraints that apply to every problem using that candidate. Put problem specific feasibility rules in the problem when they depend on domain data.

Before adding a custom representation, ask whether a built-in vector plus a decoding function is simpler. [Searching another representation](/reference/candidate-model#searching-another-representation) explains this approach. A direct representation is most useful when it also enables meaningful creation and variation operators.

## Next steps

- [Objectives and candidates](/guide/fundamentals/objectives) continues the guide with objective direction and evaluated candidates.
- [Choose compatible operators](/guide/fundamentals/operators)
- [Define evaluation and objective direction](/guide/fundamentals/problems)
