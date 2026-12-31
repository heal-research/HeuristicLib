# Declaring invariants

Declare the properties that every candidate in a search space satisfies. Then tell validation what each operator needs from its inputs and preserves in its outputs.

<InvariantCheck>

All three mutators face the same requirement. A swap preserves two set bits. A flip can break that rule. A missing declaration leaves validation unable to report the mismatch.

</InvariantCheck>

[Validation and invariants](/guide/fundamentals/invariants-and-validation) shows how a caller encounters these checks. Below, implement the declarations and [test them against actual candidates](#declarations-are-claims-so-check-them).

## The three pieces

### An invariant is a property a candidate can have

`ICandidateInvariant<TCandidate>` is a named property, ordinarily a record so equality is by value:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/InvariantDocumentationSpecs.cs#invariant-declaration{csharp}

`Implies` is the one member with a non-obvious job. It answers whether holding _this_ invariant is enough to guarantee another one, and defaults to value equality. Override it where one invariant is strictly stronger:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/InvariantDocumentationSpecs.cs#invariant-implies{csharp}

An exact cardinality of 5 implies "at least 2", so an operator requiring the latter is satisfied by a space guaranteeing the former.

Nothing enumerates invariants. Any type may declare a new one, and a custom search space is expected to.

### A search space states what its members satisfy

Override `Invariants`, as `FixedCardinalityBoolVectorSearchSpace` does:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/InvariantDocumentationSpecs.cs#search-space-invariants{csharp}

The default `ValueArray<T>` is empty. A space that declares no invariants gives an operator no output invariant to answer for, so the output check passes for every operator over its candidate representation. An operator that requires an invariant is still rejected there, because nothing the space declares entails it.

### An operator states its side of the deal

`IOperatorContract<TCandidate>` has two halves, and they decide two independent checks. The first is `Ensures`. `BitSwapMutator` declares it like this, with `MutateCandidate` left out here:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/InvariantDocumentationSpecs.cs#operator-contract{csharp}

`Ensures` is three-valued, and the third value is the important one:

| Answer  | Meaning                                                  | Effect                         |
| ------- | -------------------------------------------------------- | ------------------------------ |
| `true`  | Every candidate this operator produces has the invariant | Compatible for that invariant  |
| `false` | The output may not have it                               | Reported as an incompatibility |
| `null`  | The operator states nothing                              | Not checked                    |

So **declaring is opt-in, per invariant**. An operator that implements nothing, or answers `null`, is never reported. Adding an invariant to a search space therefore does not invalidate operators that make no claim about it.

`Ensures` describes the operator's output. For a mutator, `true` means it keeps the invariant of its input. For a creator, it means every created candidate has it.

A repair also produces the invariant when its input does not have it. It says so with `Restores`, which answers `false` by default:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/InvariantDocumentationSpecs.cs#operator-restores{csharp}

`BitSwapMutator` does not restore the cardinality. It keeps the number of set elements, also when that number is wrong. [Operators in a sequence](#operators-in-a-sequence) shows what the answer changes.

The other half is `Requires`, the invariants an operator needs of the candidates handed to it:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/InvariantDocumentationSpecs.cs#operator-requires{csharp}

An operator that swaps the second set element cannot be handed a candidate with fewer than two, so it is usable over a fixed cardinality space with a cardinality of at least two and not over an unconstrained one. A bit flip fails the other way: it accepts every bool vector, and its output can leave a fixed cardinality space. Neither check finds the other's failure, so both run.

## How the two invariant checks run

Given an operator and a search space:

1. **Output check.** For each invariant the space states of its members, if the operator's `Ensures` answers `false`, the operator's output may leave the space.
2. **Input check.** For each invariant in `Requires`, if no invariant the space states `Implies` it, the operator may be handed a candidate it cannot accept.

Each failure becomes a diagnostic naming the invariant that decided it, so a message says which operator to change and why.

## A composition answers for what it resolves

Validation asks each configuration about itself and then follows the children it declares as parameters, so an
operator nested inside a composition is checked with the rest of the graph. A child is checked against its owner's
run and search space. A composition that resolves a child under different types declares those types on the child's
parameter with `ChildExecution`, and the types of the child and everything below it are checked against them instead.
Invariants are not checked there, because the search space the child runs over is only known during the run.

A composition that can derive that search space, such as an algorithm that searches another representation than the
problem's, also returns it from the parameter's `ChildSearchSpace`, created with `TypedSearchSpace.Of`. The invariants and
settings of the child and everything below it are then checked against the derived search space.

The walk reaches a child only through its declaration. A composition that leaves a child undeclared loses the check
for that child. It does not get a wrong answer. An entry of a `ReferenceListParameter` names a configuration that lives
elsewhere in the graph and is checked there. A value declared with a `SettingParameter` is data, even when its type
closes over a configuration, so it is not checked.

To declare children in your own composition, see
[Writing compositions](/extend/writing-compositions#declare-children-with-a-specific-part). To resolve a child under
another problem and declare that on its parameter, see
[Resolve an operator under another objective](/extend/writing-operators#resolve-an-operator-under-another-objective).

### Operators in a sequence

Some compositions run their children one after another, such as a pipeline or `crossover.TransformWith(repair)`. Validation
checks each of them at its place in the sequence:

- A step may break an invariant that a later step restores. `BitFlipMutator` followed by a cardinality repair keeps candidates
  in a fixed cardinality space.
- A step that requires an invariant is reported when an earlier step breaks it and none in between restores it.

A repair counts only when it always runs. At a rate below one, or before the step that breaks the invariant, the report
stays.

The slots of an algorithm are not a sequence for validation, so a repair in the refiner slot does not make up for a crossover
that breaks an invariant. Attach the repair to the crossover instead.

A composition of your own that runs its children in order implements `ISequentialOperator` and lists them in `Stages`, in the
order of their parameters. It answers `Ensures`, `Restores` and `Requires` with `EnsuresInSequence`, `RestoresInSequence` and
`RequiresInSequence` of `OperatorContractComposition`. A child that runs again on its own result is listed twice in a row.

## Declarations are claims, so check them

Nothing forces `Ensures` to be truthful. An operator can claim to preserve cardinality and not do it, and the compatibility check believes it. The check compares declarations and does not execute operators.

`OperatorContractVerification.Verify`, from `HEAL.HeuristicLib.Operators`, closes that loop by running the operator over sample candidates and testing the result with `Holds`:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/InvariantDocumentationSpecs.cs#verify-contract{csharp}

Samples outside the search space check the invariants that the operator restores. Include some for a repair.

Compatibility checking never calls `Holds`. It compares declarations. `Verify` is where `Holds` is applied to actual
output.

Write this test for any operator that declares a contract. Validation trusts every declaration, so a declared
invariant that does not hold lets an operator through that leaves the space.

## Next steps

- [Validation and invariants](/guide/fundamentals/invariants-and-validation) explains when validation runs and what it reports.
- [Write an operator](/extend/writing-operators) shows how to implement the operator the contract belongs to.
- [Search spaces](/guide/fundamentals/search-spaces) lists the built-in spaces.
