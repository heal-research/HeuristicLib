# Finding compatible components

Offer users only the components that fit. A compatibility query checks every catalog entry against a slot and reports whether it is compatible, conditional or incompatible. It constructs nothing, so it also works on an incomplete draft.

The examples build a genetic algorithm for `IAlgorithm<RealVector>` that mutates one position with Gaussian noise of strength 0.1, for the four-dimensional Sphere problem.

::: details Namespaces for the examples
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#imports{csharp}
:::

## Choose a root algorithm

Before a draft exists, ask which entries fit the root slot:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#compatibility-root{csharp}

The problem signature names the search space and problem of the planned run, here a `TestFunctionProblem` with its bounded real-vector search space. Omit it when the problem is still unknown.

Algorithms also differ in the search state that they produce. A genetic algorithm produces a `PopulationState<RealVector>`, and `CMAEvolutionStrategy` a state of its own. The query checks each algorithm with the state that it declares, so the answer covers all of them. If your program only runs algorithms with one search state, name it in an execution signature:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#compatibility-root-state{csharp}

This answer leaves out `CMAEvolutionStrategy`.

`FindCompatible` returns one `ConfigurationMatch` for each describable entry, ordered by identifier. A match holds the entry's description bound to the slot and its `Compatibility`. Unless it is compatible, it also holds a `Reason` with a code for the program and a message for the user.

The genetic algorithm is `Conditional` with the code `children-required` and the message `Execution support depends on the selected children.` Its creator, crossover and mutator are still to be chosen. `RealVector.GaussianMutator` is `Incompatible`, because a mutator is no algorithm. Pass a closed configuration class or interface as the root. An open type such as `IAlgorithm<>` throws an `ArgumentException`.

## Fill a child slot

Query a draft when a user opens a child selector. The draft needs only the owners along the path. Continue with the catalog and problem from above:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#compatibility-slot{csharp}

The identifier, decision and reason are what an editor displays. For a client in another language, `ToJson()` writes them for all matches, as [Integrating external applications](/guide/interop/configuration#offer-choices) shows. Several entries can fill the mutation slot. These three show the possible answers:

| Entry                        | Sphere problem | No problem  | Unbounded real vectors |
| ---------------------------- | -------------- | ----------- | ---------------------- |
| `RealVector.GaussianMutator` | Compatible     | Conditional | Incompatible           |
| `PipelineMutator`            | Conditional    | Conditional | Conditional            |
| `CountedOperator`            | Conditional    | Conditional | Conditional            |

Gaussian mutation clamps to the bounds of the search space. With the Sphere problem it is compatible. Without a problem its code is `execution-unknown`. Over `ISearchSpace<RealVector>`, which has no bounds, the code is `unsupported-execution`.

The pipeline and the counting wrapper stay conditional with the same reason as the genetic algorithm. Their support depends on the mutators they will hold. Entries of another role, such as `TournamentSelector`, and mutators for other candidates, such as `Permutation.SwapMutator`, are incompatible with this slot.

- **Compatible** means that the declared slot and the known execution requirements fit.
- **Conditional** means that the decision depends on something still open: an unresolved type argument, an unknown problem or search state, the children still to be selected or the instance's own support check.
- **Incompatible** means that a declared requirement fails.

The code tells what the decision depends on. The [configuration format](/reference/configuration-format#compatibility-answers) lists every code.

A path can cross references and list entries, such as `Mutator.ChildOperators[0]`. The owners along the path must exist, but the target can be absent. Only child slots can be queried, so a setting such as `PopulationSize` throws an `ArgumentException`. For an input that holds references, offer the definitions already in the document instead.

If you hold the slot's description, for example `Parameters["Mutator"]` of the [bound genetic algorithm](./descriptions#describe-an-entry-for-a-slot), `catalog.FindCompatible(slot, execution)` gives the same answer.

## Replace a child

When the slot already holds a child, the query answers what could replace it. The current child does not constrain the answer. Querying `Mutator` in a complete document with a Gaussian mutator lists the same mutators as the empty slot.

Siblings, other list entries and other uses of a referenced definition still constrain the answer. In a cycle, the other algorithms determine the search state:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#compatibility-replace{csharp}

`Algorithms[0]` asks what could replace the only algorithm. Nothing else in the cycle names a search state, so `SharingAlgorithm`, which takes its search state from the algorithm it wraps, stays unbound and conditional. `Algorithms[1]` asks what could follow the genetic algorithm. The genetic algorithm fixes the search state, so `SharingAlgorithm` binds to `SharingAlgorithm<RealVector, PopulationState<RealVector>>`. Neither query changes the draft.

## Limits of the answer

A compatibility query reads declarations only. Check the completed document with `CheckBuild` and validate the built algorithm before you run it, as [Constructing configurations](./construction) shows.

- **Problem of the root.** For a slot in a draft, name the problem that the root solves. The answer stays conditional below a parent that can give its children another problem and below a wrapper whose types are not all known yet, such as a `CountedAlgorithm` without its `Observation`. The query never constructs a parent to learn more.
- **Execution at the slot.** An execution signature describes the slot itself instead. Pass the execution that the slot receives when you know that a parent changes it.
- **Own support checks.** The query applies the static execution checks of the HeuristicLib base classes. A component that implements or overrides `Supports` itself stays conditional, even when you pass a problem or an execution.
- **Generic matching.** Fully specified types match by CLR assignability, including covariance. Inference for open types matches type arguments exactly. It does not search for a common base type through variance and does not infer an argument from an array element type such as `T[]`. Constraints such as `class`, `struct`, `new()` or constraints between type parameters can remain unchecked.
- **Several contracts.** An entry that can fill an open slot in more than one way stays conditional until the slot is refined.
- **Skipped entries.** The query leaves out entries that cannot be described. `catalog.Validate()` reports why.

## Next step

[Write a configuration document](./documents) that records the chosen algorithm, mutator and settings.
