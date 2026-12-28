# Writing operators

Implement an adjacent swap for a permutation, then see when a stateless operator needs its own executor. Check the [operator catalog](/reference/operators) and [existing compositions](/guide/fundamentals/operator-composition) first.

If you know the role, jump to the [stateless example](#implement-a-stateless-operator), [private execution data](#keep-private-execution-data-in-an-executor) or [contract tests](#test-the-contract).

## Choose the operator role

Pick the role an algorithm already expects.

| Role         | Implement it when you need to                             |
| ------------ | --------------------------------------------------------- |
| Creator      | Produce initial candidates                                |
| Evaluator    | Calculate objective vectors outside the problem           |
| Selector     | Choose candidates from a population                       |
| Crossover    | Combine parent candidates                                 |
| Mutator      | Change one candidate at random                            |
| Neighborhood | Go through the neighbors of a candidate in a local search |
| Refiner      | Improve a candidate after variation                       |
| Replacer     | Decide which candidates survive                           |
| Interceptor  | Transform a produced search state                         |
| Terminator   | Decide when an algorithm stops                            |

[Write a move](/extend/writing-moves) covers neighborhoods and mutators whose changes the problem can score. When no role fits, [define a new operation](/extend/defining-operations).

## Choose an authoring path

| Path              | Typical base                  | Use when                                                                                     |
| ----------------- | ----------------------------- | -------------------------------------------------------------------------------------------- |
| Single candidate  | `SingleCandidateMutator<...>` | Each item can be processed independently and the role offers a single-candidate base         |
| Stateless         | `StatelessEvaluator<...>`     | The operation needs configuration values but no mutable execution data                       |
| Explicit executor | `Evaluator<...>`              | The operator resolves child operators or needs complete control over its execution structure |

Every role except the neighborhood offers the stateless and explicit executor paths. A neighborhood derives from `MoveNeighborhood<...>` or from `Neighborhood<...>` with an explicit executor. The stateless bases derive from the unprefixed role base. An explicit executor derives from the unprefixed base directly.

Creators, crossovers, mutators, refiners and evaluators also offer a single-candidate base, such as `SingleCandidateMutator<...>`. Implement the method for one item, such as `MutateCandidate` or `CrossParents`. The base handles the batch and forks a random number generator per item.

Users can run the items concurrently with the inherited `MaxDegreeOfParallelism`. [Run batches in parallel](/guide/execution/running-algorithms#run-batches-in-parallel) explains when that pays off. Each generator is forked from the item's batch position, so the setting does not change the random draws. An item method that changes shared state can still give different results. Failures also surface differently. A sequential batch throws the failing item's exception, while a concurrent batch wraps the failures in an `AggregateException`.

## Implement a stateless operator

This mutator swaps two adjacent elements, so its result stays a permutation:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/OperatorAuthoringDocumentationSpecs.cs#adjacent-swap-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Extending/OperatorAuthoringDocumentationSpecs.cs#adjacent-swap-mutator{csharp}

Assign it anywhere an `IOperator<Mutation, Permutation>` is expected:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/OperatorAuthoringDocumentationSpecs.cs#adjacent-swap-usage{csharp}

A stateless operation receives what it reads as arguments. That is the search space and problem at the arities that name them, and the objective for selection and replacement. Its configuration values must not change during execution. This evaluator reads its search space and problem. It evaluates the problem at the candidate moved into the bounds, so a candidate outside them scores as the nearest one inside:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/EvaluatorAuthoringDocumentationSpecs.cs#evaluator-authoring-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Extending/EvaluatorAuthoringDocumentationSpecs.cs#clamping-evaluator{csharp}

A search space checks its own bounds when it is constructed, so an operation that receives one can use them as they are. If your operator also offers a static method that takes bounds directly, as the library operators do, call `BoundedRealVectorSearchSpace.ThrowIfInvalidBounds` or `IntegerVectorSearchSpace.ThrowIfInvalidBounds` before drawing randomness. To choose between code paths instead of rejecting the bounds, ask `AreValidBounds`, which returns the answer without throwing. Both apply the same rule as the constructors. An operator that samples within real bounds or scales by their width also needs them finite, while a search space may be unbounded. It uses `AreValidFiniteBounds` and `ThrowIfInvalidFiniteBounds`, which add that requirement to the same rule.

## Choose an arity

Each role base comes in three arities. Name only the types the operation reads:

| Declared as                                                  | Operation receives                    | Use when                                       |
| ------------------------------------------------------------ | ------------------------------------- | ---------------------------------------------- |
| `SingleCandidateMutator<TCandidate, TSearchSpace, TProblem>` | parent, random, search space, problem | The operation depends on the problem           |
| `SingleCandidateMutator<TCandidate, TSearchSpace>`           | parent, random, search space          | The operation depends on the search space only |
| `SingleCandidateMutator<TCandidate>`                         | parent, random                        | The operation depends on the candidate only    |

The arity changes what the author declares, not where the operator fits. **A slot names only the operation and the candidate.** `AdjacentSwapMutator` fills any `IOperator<Mutation, Permutation>` slot, and so does a mutator written for one specific problem. A run with other types refuses that one before it starts, see [Operator type compatibility](/guide/fundamentals/invariants-and-validation#the-other-question-was-it-written-for-this-run-at-all).

Interceptor and Terminator keep `TSearchState` at every arity, because they transform or inspect a search state. `Terminator<TCandidate>` serves conditions that read no input at all, such as elapsed time or cancellation. A terminator that only reads the population declares `IPopulationState<TCandidate>` as its state, as `TargetTerminator` does, so it works with every algorithm whose state has a population.

## Keep private execution data in an executor

Never store counters, caches or other run data in configuration properties. Put them in an executor.

An operator with an explicit executor overrides `CreateExecutor`. The hook receives a typed scope with the bound `Problem` and `SearchSpace`, resolves the declared children and returns a private nested `Executor`. The executor derives from the role's executor base, such as `EvaluationExecutor<TCandidate>`. Pass it what it reads through its constructor and keep mutable data in its fields. This evaluator forwards to a child evaluator, such as `new ForwardingEvaluator(new ClampingEvaluator())`:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/EvaluatorAuthoringDocumentationSpecs.cs#forwarding-evaluator{csharp}

`TryScore` answers a local search that asks for the qualities of neighbors without building them. An evaluator that changes no quality passes the call on. [Decide about scores in an evaluator](/extend/writing-wrappers#decide-about-scores-in-an-evaluator) covers the other cases. The stateless and single-candidate evaluator bases answer it themselves.

`[property: Parameter]` [declares the child](/extend/declaring-parameters), so validation and substitution reach it. Each construction starts with fresh fields. Resolving the same configuration and problem again in one scope reuses the executor. To share fields such as a cache, users share the configuration with `Sharing`, see [Sharing executors](/guide/fundamentals/configurations#sharing-executors). Make data that is shared on its own a separate node. Executors are never disposed, so the caller owns any dependency that needs cleanup.

Your operator is observed through `Invocations`, such as `mutator.Invocations`, like a built-in one. See [Analysis of algorithm runs](/guide/execution/observability-and-analysis).

## Support cancellation

Canceling a run's token [cancels the run](/guide/execution/running-algorithms#cancel), also in the middle of an iteration. Single-candidate operators need no code for this, because their base checks the token between candidates.

If the work on one candidate takes long, write an executor and pass it `scope.CancellationToken`:

<<< ../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#cancelable-refiner{csharp}

Call `ThrowIfCancellationRequested()` regularly and do not return early instead. The caller could not tell an unfinished result from a finished one. The executor is not used again after a cancellation, so it does not have to restore its fields.

## Read crossover parents in order

A crossover receives each pair as `Parent1` and `Parent2`. Algorithms pair the selected candidates in order, the first with the second, the third with the fourth and so on, and do not sort them. If the operation treats one parent as the better one, take it from `Parent1`, state that in the operator's documentation and point users to `OrderedParentPairsSelector`, which puts the better candidate of each pair first.

## Adaptable parameters

To read a value that changes during the run, resolve an `IConfigurationNode<IAdaptation>` child in `CreateExecutor` and apply it to the configured base value. `IAdaptation` is in `HEAL.HeuristicLib.Operators`. `GaussianMutator` does this for `MutationStrength`. [Adaptable parameters](/guide/fundamentals/operator-composition#adaptable-parameters) shows the wiring.

## Resolve an operator under another objective

A selector or a replacer ranks candidates by the objective of the problem it is bound to, and a run binds every operator to the run's problem. An algorithm that needs an operator to rank by another objective than its problem's does not pass the objective to the operator. It resolves the operator under a problem that has that objective.

The example algorithm creates a sample of candidates and keeps the sample's best candidate under a maximizing objective with the `BestSelector` it holds, which it resolves under a problem that maximizes. In the example's run, whose problem minimizes, that is the sample's worst candidate. The algorithm is written for real vectors in a `BoundedRealVectorSearchSpace`, because the signature it declares for its selector names the search space. Use these imports in a C# project with implicit system usings enabled:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/OperatorObjectiveDocumentationSpecs.cs#operator-objective-imports{csharp}

The delegating problem forwards the evaluation and the search space of the problem of the run and states the objective it was given. It forwards nothing else, so it does not preserve capability interfaces of the run's problem, such as a known optimum, and an operator that reads one of them cannot be resolved under it:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/OperatorObjectiveDocumentationSpecs.cs#operator-objective-problem{csharp}

The algorithm's `CreateExecutor` creates that problem once and resolves the selector through a typed view of its scope. The selector parameter declares, with `ChildExecution`, that its child runs under the delegating problem instead of the problem of the run. Preflight validation reads that declaration, so it checks the selector against the problem it is resolved under. Without it, preflight asks the selector about the algorithm's own signature, and a selector written for the delegating problem, one that reads something only that problem has, is rejected before the run starts. A selector such as `BestSelector`, which accepts any problem, would hide the mismatch. State the same types the hook resolves the child under. The rest of `WorstOfSampleAlgorithm` is an ordinary [iterative algorithm](/extend/writing-algorithms#implement-an-iterative-algorithm).

<<< ../../test/HeuristicLib.Tests.Docs/Extending/OperatorObjectiveDocumentationSpecs.cs#operator-objective-resolution{csharp}

Four rules apply:

- **One problem object is the single source of the objective** for everything resolved under it: the operator, its child operators, refiners and observation records all read the objective of that problem.
- **Create the problem once per `CreateExecutor`**, not per call. A scope keeps one executor for each configuration and problem object, so every new problem object gets new executors that the scope retains. See [Sharing executors](/guide/fundamentals/configurations#sharing-executors).
- **The view is the same scope, not a child scope.** Executors resolved through it sit beside the executors of the run's problem, and sharing and run results behave as before.
- **Declare the signature of the child on its parameter.** The resolution is typed by the delegating problem, so the parameter's `ChildExecution` names the same types. It also tells validation that the child runs on another problem, so a selector that needs a total order is not rejected because the run's own objective has none. Declare it for that reason even when the other problem has the types of the run's problem.

`ObjectiveProjectingSelector`, which `selector.OnObjective(index)` creates, is the built-in use of this pattern: it resolves its selector under a single-objective view of the problem.

This binds an operator to one fixed objective. An objective that changes during a run is not an argument of an operator: see [an objective that changes during a run](/extend/writing-algorithms#an-objective-that-changes-during-a-run).

## Check your own settings

Override `Validate` when some values of a setting leave the operator nothing meaningful to do. This excerpt of a creator checks one setting by itself and one against the search space:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/OperatorAuthoringDocumentationSpecs.cs#operator-validation{csharp}

`[Parameter]` generates `CenterParameter` and `AttemptsParameter`, which the checks use to name the setting at fault. [Declaring parameters](/extend/declaring-parameters) shows the generated code and how to write it without the generator.

The first argument states what must hold. The parameter tells the user which setting to change, so the report reads `Creator.Attempts: must be positive, but is 0`. Use the overload without a parameter when no single setting is at fault. `ObjectiveValidationExtensions` in `HEAL.HeuristicLib.Execution` builds checks against the problem's objective on these two overloads: `RequireTotalOrder()` when the operator compares any two objective vectors, `RequireSingleObjective()` when it serves one objective only, and `RequireOneValuePerObjective(Target, TargetParameter)` for a setting that holds one value per objective. If the operator compares by a total order only for some values of a setting, such as a positive number of elites, pass that parameter as in `RequireTotalOrder(ElitesParameter)`. A check of your own can be an extension over `Require` in the same way.

The parameter overload reports the code `invalid-setting`, and the overload for the whole configuration reports `invalid-configuration`. Supply a code of your own when a client can respond to one particular failure. With the code `sampling.center-length` from the example, an editor can offer to resize the center. Keep a published code stable, because clients compare it. Write the requirement for the person who edits the configuration.

Creating a run calls `Validate` for every configuration in the graph before it builds anything. Resolution calls it again right before it builds the configuration, so `CreateExecutor` needs no checks of its own. Four rules apply:

- **Reject only what cannot run.** An unusual value with an obvious behavior, such as a negative rate that never applies, stays accepted.
- **Report instead of throwing**, so that one validation lists everything to change.
- **Skip what the context does not know.** `context.Problem` and `context.SearchSpace` are null when validation does not know them yet, for example below a child that runs on another problem.
- **Check only the operator itself.** Its children have their own `Validate`.

Algorithms have the same protected hook. A consumer-defined role implements `IConfigurationNode.Validate`.

## Test the contract

Test the operator directly before placing it in an algorithm. Check these properties where they apply:

1. The result belongs to the search space.
2. The same input and random seed produce the same result.
3. The input candidate remains unchanged.
4. Concurrent calls safely coordinate access to shared mutable execution data.

An operator that keeps or requires invariants [declares them](/extend/declaring-invariants). Test that the declaration holds.

## Next steps

- [Write a composition](/extend/writing-compositions) when the operator coordinates child operators. Its [stateful composition](/extend/writing-compositions#a-complete-stateful-composition) implements a complete round-robin mutator with a cursor in its executor.
- [Write wrappers](/extend/writing-wrappers) for runtime policies around the executors of selected operators.
- [Write an algorithm](/extend/writing-algorithms) when the state transition or control flow is new.
- [Operator implementation](/contributing/architecture/operator-implementation) states the rules the library's own operators follow.
