# Validation and invariants

Why can a mutator compile and still fail when you create a run? A slot checks the candidate type and role. Validation also checks the [run types](#the-other-question-was-it-written-for-this-run-at-all), [candidate invariants](#operator-invariants) and [settings](#settings).

If you are still choosing operators, [query the catalog](/guide/configuration/compatibility) to narrow the choices. Once you have a configured algorithm, check it against the actual problem as described below.

## Check whether an operator fits your search space

For compatibility with a problem and search space, check two things.

1. **Was it written for the run's types?** An operator names the search space and problem it reads. A run over another
   space or problem cannot use it.
2. **Does it keep candidates inside the search space?** A search space states properties its members have, and an
   operator states which of them its output keeps. An operator that breaks one of them can produce
   candidates outside the space.

A slot of an algorithm only names the candidate type and the operation, so the compiler accepts every bool vector
mutator in a mutator slot. `BitFlipMutator` flips elements independently, so it keeps the length of a `BoolVector` and
can change the number of set elements. Over a `FixedCardinalityBoolVectorSearchSpace`, whose members all have the same
number of set elements, it fails both checks: it is written for `BoolVectorSearchSpace`, and it declares that it does
not keep the cardinality.

```csharp
var constrained = new FixedCardinalityBoolVectorSearchSpace(length: 4, cardinality: 2);

// Accepted by the compiler, refused when a run over the constrained space is created.
IOperator<Mutation, BoolVector> flip = new BitFlipMutator();

// Swaps one set and one cleared element, so the number of set elements is unchanged.
IOperator<Mutation, BoolVector> swap = new BitSwapMutator();
```

Use `BitSwapMutator` over a fixed cardinality space. Creating a run checks both questions before the run starts, as
[When validation happens](#when-validation-happens) shows.

The second check compares what the space and the operator **declare**. It does not run the operator. An operator that
declares nothing about cardinality is not reported, even if its output can change the count, and an operator whose
declaration is wrong is believed. [Declarations are claims, so check them](/extend/declaring-invariants#declarations-are-claims-so-check-them)
shows how to test a declaration against sample candidates.

## Operator invariants

An **invariant** is a candidate property. Search spaces declare what members satisfy. Operators declare what inputs require and outputs preserve. [Declare and test your own invariants](/extend/declaring-invariants).

<InvariantCheck>

The invariants a fixed cardinality space states, against what three mutators declare about their output. An operator that declares it does not keep an invariant is refused. One that declares nothing is not reported.

</InvariantCheck>

An operator that breaks an invariant is accepted when a repair always follows it in the same composition, as in `new BitUniformCrossover().TransformWith(repair)`. The repair must [declare that it restores the invariant](/extend/declaring-invariants#operators-in-a-sequence). A repair in the refiner slot of an algorithm does not count, because validation does not know the order in which an algorithm calls its slots.

## Operator type compatibility {#the-other-question-was-it-written-for-this-run-at-all}

Invariants answer what an operator _does_. A separate question comes first: can it run here at all? An operator
authored for a specific search space or problem names it in its type arguments, and the run supplies its own:

```csharp
// Written for one specific problem.
public sealed record TravellingSalesmanSpecificCrossover
    : SingleCandidateCrossover<Permutation, PermutationSearchSpace, TravelingSalesmanProblem>
{
    public override Permutation CrossParents(
        Parents<Permutation> parents,
        IRandomNumberGenerator random,
        PermutationSearchSpace searchSpace,
        TravelingSalesmanProblem problem)
    {
        // ...
    }
}
```

Put that crossover in an algorithm running over a different permutation problem and the run is refused. The decision
uses only types, so nothing is built to reach it:

- An operator accepts a run whose search space and problem are its declared types or narrower ones. An operator written
  for `BoundedRealVectorSearchSpace` accepts a run over that space or a type derived from it.
- An operator that names no search space or problem, such as `SingleCandidateMutator<Permutation>`, accepts every run
  over its candidate type.
- Algorithms and terminators are also checked against the search state of the run.

Pre-run validation and execution apply the same type rules to configurations reached through declared parameters.
An executor can still fail during construction, and a child created at runtime outside the declared graph is
first checked for type compatibility when the run resolves it.

Validation follows the children a composition declares, so nested operators are checked with the rest of the graph. [A composition answers for what it resolves](/extend/declaring-invariants#a-composition-answers-for-what-it-resolves) states how a composition declares a child resolved under other types.

## Settings a configuration cannot run with {#settings}

Validation rejects settings that prevent execution, such as a zero population. It accepts [unusual but executable settings](./configurations#setting-values-outside-the-intended-range).

- **The search space.** A `FullTreeCreator` depth must fit the search space's depth and length limits, and a `NormalDistributedCreator` needs one mean per dimension or a single mean for all.
- **Objective.** Ranking requires a [total order](./objectives#without-a-total-order). Choose `MultiObjective.WeightedSum` for a weighted ranking or `NSGA2` to preserve tradeoffs.

[Check your own settings](/extend/writing-operators#check-your-own-settings) shows how a component of your own takes part.

## When validation happens

**Creating a run validates by default.** The whole configuration graph is checked before the run exists — all three questions, everywhere they apply:

```csharp
var run = algorithm.CreateRun(problem, random);
// InvalidOperationException: The configuration cannot run:
//   - Mutator: BitFlipMutator was not written for an execution over
//     FixedCardinalityBoolVectorSearchSpace with FuncProblem<BoolVector, ...> producing
//     PopulationState<BoolVector>.
//   - PopulationSize: must be positive, but is 0
//   - Mutator: BitFlipMutator does not ensure Cardinality(2), which
//     FixedCardinalityBoolVectorSearchSpace requires of its members, so its output may leave
//     the search space.
```

`RunStreaming`, `RunToCompletion` and `RunToCompletionAsync` go through `CreateRun`, so they validate too.

**Opt out with `validate: false`** when deliberately running a configuration whose declared contracts do not hold — while an operator is being written, or to observe what a mismatched operator actually does:

```csharp
var run = algorithm.CreateRun(problem, random, validate: false);
```

**Ask without running** when the answer is wanted as a report rather than as an exception:

```csharp
var report = algorithm.Validate(problem);

foreach (var diagnostic in report.Diagnostics)
{
    Console.WriteLine($"[{diagnostic.Code}] {diagnostic}");
}
```

`algorithm.ValidateAndThrow(problem)` is the same check as a guard clause. `SearchConfigurationValidation.Validate(configuration, searchSpace)` checks any configuration — a single operator, a composition — against a space directly, without a problem. It skips the checks that need the objective or the run's types.

`ValidationContext`, `ObjectiveValidationExtensions` and `WeightedChoiceValidationExtensions` are in the `HEAL.HeuristicLib.Execution` namespace. `SearchConfigurationValidation`, `ValidationReport`, `ValidationDiagnostic`, `ValidationLocation`, `ValidationSegment` and `ValidationCodes` are in `HEAL.HeuristicLib`. The report exposes its diagnostics as a `ValueArray<ValidationDiagnostic>`.

Every form reports **every** failure it finds rather than stopping at the first, so one pass tells you everything to fix.

::: warning Resolution does not check invariants
Invariants are checked only when a run is created. Resolving an executor directly through `ResolutionScope.Resolve`
skips that check, just as `validate: false` does. Resolution still checks the types, and it checks the settings of each
configuration right before it builds it. Call `ValidateAndThrow` first when you want the same checks as `CreateRun`.
:::

## Validation scope {#what-the-walk-covers}

Validation follows declared parameters, including nested operators and stages that resolve lazily. Undeclared children remain invisible until resolution.

For a child running on another problem, `ChildExecution` declares its types. `ChildSearchSpace` enables invariant checks when the space is known, as for a component of a composite candidate. Checks requiring the new problem wait until construction.

Each diagnostic has a location that leads from the validated configuration to the operator or setting. `Path` shows it as text, which is empty for the validated configuration itself:

```csharp
var pipeline = PipelineOperator.Create(new BitSwapMutator(), new BitFlipMutator());
var report = SearchConfigurationValidation.Validate(pipeline, constrained);

Console.WriteLine(report.Diagnostics.Single().Path); // ChildOperators[1]
```

An editor can follow `Location.Segments` instead of parsing the path. Use the `Code` to decide how to respond, such as `invalid-setting` for a setting that must change. `ValidationCodes` defines the [codes](/reference/configuration-format#codes). Their meaning does not change when the wording of a message does.

Resolution checks type compatibility even with `validate: false`. Errors identify incompatible slots by path or report the types required by the operator.

A composition's own failure is suppressed when a child already reported the same invariant. A composed operator inherits its children's limits, so repeating them would bury the one diagnostic naming the operator you actually have to change.

The walk runs once per validation and never during a run, so it costs nothing per iteration.

## Choose the right check

| Question                                                  | Use                                                                                                  |
| --------------------------------------------------------- | ---------------------------------------------------------------------------------------------------- |
| Can this configuration be used for this problem at all?   | `CreateRun` by default, or `Validate` and `ValidateAndThrow` up front                                |
| Does this one candidate belong to the search space?       | `ISearchSpace.Contains`                                                                              |
| Does my operator's output actually keep what it declares? | `OperatorContractVerification.Verify`, from `HEAL.HeuristicLib.Operators`, in a test of the operator |

Validation refuses an incompatible configuration and never repairs a candidate. An operator that can leave its space
repairs or rejects the candidate itself, or a repair behind it does. A search space that states no invariants gives the output check nothing to
check. The input check still applies: an operator that `Requires` an invariant is refused over that space, because
nothing the space states implies it.

## Next steps

- [Analyzers and observations](/guide/execution/observability-and-analysis) shows how to measure a validated search.
- [Configurations](/guide/fundamentals/configurations) — the configuration graph that validation walks.
- [Search spaces](/guide/fundamentals/search-spaces) — the spaces these invariants describe.
- [Operators](/guide/fundamentals/operators) — choosing operators for a representation.
- [Operator composition](/guide/fundamentals/operator-composition) — how composed operators combine their children's contracts.
- [Declaring invariants](/extend/declaring-invariants) — invariants and contracts for components of your own.
