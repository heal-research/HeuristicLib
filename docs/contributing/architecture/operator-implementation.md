# Operator implementation

Choose the implementation path for an operator family or a new role. For a first custom operator, use the [authoring walkthrough](/extend/writing-operators).

Operator configurations build their executors in a `CreateExecutor` hook that resolution calls for every build ([Execution nodes](/contributing/architecture/execution-nodes#construction-hooks)). Each construction resolves the executor's children through its scope, initializes its private fields and reads any configured run results.

| Question                                           | Contract                                                      |
| -------------------------------------------------- | ------------------------------------------------------------- |
| What problem or search space can the operator see? | [Arities](#arities)                                           |
| How does it receive children?                      | [Wrapping and multi operators](#wrapping-and-multi-operators) |
| What does a new role need?                         | [Operations](#operations)                                     |
| Which mistakes are diagnosed automatically?        | [Roslyn analyzer guardrails](#roslyn-analyzer-guardrails)     |

## Single-candidate bases

Some roles add a single-candidate base as a further stateless convenience, for operations that apply independently to each item of a batch: `SingleCandidateMutator<...>`, `SingleCandidateCrossover<...>`, `SingleCandidateCreator<...>`, `SingleCandidateRefiner<...>` and `SingleCandidateEvaluator<...>`. A role gets such a base only when independent per-item application is a genuine shape for it, so Selector, Replacer, Interceptor and Terminator have no equivalent. Developer guidelines [§ 8.14](/contributing/developer-guidelines#§-8-14-say-item-for-a-split-call-and-candidate-for-the-candidates) states when a name says item and when it says candidate.

The single-candidate method has its own name so it stays distinct from the batch operation it drives. The default is the role's verb followed by `Candidate`: `MutateCandidate`, `CreateCandidate`, `RefineCandidate` and `EvaluateCandidate`. `CrossParents` is the deliberate exception, because a crossover crosses one `Parents<TCandidate>` group into one candidate, so its unit is a parent group rather than a candidate. A creator receives no input at all, so `CreateCandidate` takes only the random number generator and the context it needs. The requested count belongs to the batch operation.

A single-candidate base owns its batch operation and seals it. A subclass that replaced the batch operation would no longer be the single-candidate operator its type claims to be, and the single-candidate method it must still implement would become unreachable. Batching is a configuration decision instead: set the `MaxDegreeOfParallelism` property to run the per-item calls concurrently. Each item receives a random number generator forked from its batch position, so the result is identical for every degree of parallelism and the choice is a performance decision rather than a semantic one. Failures follow the Task Parallel Library: a sequential batch throws the failing item's original exception, and a concurrent batch throws an `AggregateException` with the item failures. An operator that genuinely needs a different batch-wise operation derives from the stateless base directly, where the batch operation is the authoring surface.

`SingleCandidateMutator` is the reference implementation of this rule. `SingleCandidateCrossover`, `SingleCandidateCreator`, `SingleCandidateRefiner` and `SingleCandidateEvaluator` follow it.

`MoveMutator<...>` does the same for one move, with the method `TryDrawMove`. It derives from `SingleCandidateMutator<...>` and seals `MutateCandidate`.

## Moves

A move is a value that implements `IMove<TCandidate>`. It is not a configuration and resolves nothing, so applying one is a method of the move and not an operation. Everything random about a move is decided when it is drawn. Applying it twice to the same candidate gives equal results, which is what lets a search score a move first and apply it later.

Drawing and listing are two operations. `Mutation` draws random neighbors, and `Exploration` goes through the neighbors of a local search. An algorithm declares the one it needs. Both hand out `Neighbors<TCandidate>`, a batch that builds a neighbor only on request.

`IMutationExecutor<TCandidate>.DrawNeighbors` with a count of n builds the candidates that `Mutate` returns for n copies of the parent and the same random number generator. Its default mutates, so an executor that only implements `Mutate` stays valid.

`IExplorationExecutor<TCandidate>.Explore` creates its batches while the search reads them. A wrapper sees one call per batch and one that finds the end. All calls of one exploration receive an equal random number generator, so a random choice stays the same within it. A wrapper that draws passes another stream on, so nested choices are independent.

A problem implements `IScoresMoves<TCandidate, TMove>` for each kind of move it can score. A score is the objective vector of the neighbor, not the difference. Algorithms ask their evaluator through `IEvaluationExecutor<TCandidate>.TryScore`. On null the algorithm builds and evaluates the neighbors. The member has no default, so that an evaluator around another one cannot lose the scores unnoticed: it passes the call on, changes the scores as it changes objective vectors, or returns null on purpose. The stateless and single-candidate evaluator bases return null for their authors. The wrappers of `Evaluation` pass it on already.

Algorithms evaluate a neighbor in full before they publish it, so rounding in the scores never adds up over a run and a wrong score ends it. `evaluator.Examine(...)` does both and compares the two values. `IMoveScoreProvider<TCandidate>.FindMoveScores<TMove>()` tells who scores a kind of move. The problem base answers with the problem itself, but only for the exact type named as `TSelf`. A derived problem overrides it to use the inherited scores or to add its own, and a problem that wraps another one overrides it to pass the scores on.

`MoveScoringEvaluator` adds scores from outside the problem. It wraps the batch, so that the added scores travel with the neighbors down to the evaluator that asks the problem. Limits, observers and evaluators that change qualities therefore handle both kinds alike, wherever the scores were added. Once scores are added, a kind of move that nobody scores is an error at the first batch that contains it. Validation cannot report it, because an algorithm sees its neighborhood as `IOperator<Exploration, TCandidate>` without the type of its moves.

An algorithm that takes many steps between two published states, such as simulated annealing, moves with `Accept(index)`, which keeps the score, and publishes only what `Confirm(index)` returns.

`IEvaluationExecutor<TCandidate>.EvaluateWithinLimit` returns only the qualities of the first candidates when a limit is used up, and `TryScore` returns only the scores of the first neighbors. `Examine` uses both and leaves the other neighbors out, so a search never moves to the fallback of a limit. `Evaluate` keeps returning the fallback, because a population needs a quality for every candidate. Like `TryScore`, `EvaluateWithinLimit` has no default. An evaluator around another one calls the same method of its child, and one that evaluates by itself returns `Evaluate`, as the stateless and single-candidate bases do for their authors. A separate question for the number of evaluations left would not do: a cache cannot answer it before the neighbors are built, a choice of evaluators does not know its child yet, and another thread can use up the limit in between.

A limit gives scores for all evaluations left but one, which it keeps for the full evaluation of the neighbor the search moves to. That one is gone when the search confirms a second neighbor, examines a batch without scores in between, or when another thread or `VerifyingScores()` takes it. `Confirm(index)` then returns null and the search stays where it is, so it never publishes an unchecked score. An empty batch tells whether its neighbors have scores at all, so a problem without scores loses no evaluation.

A search that finds nothing better can end with the kept evaluation unused, one below the limit. A run that waits for a budget of the same size would then go on forever. A search that does not end by itself, such as simulated annealing, therefore ends when `Examine` leaves out every neighbor.

## Arities

Every ordinary arity of a role uses the same executor base. The arity lives in the authoring bases: the base performs the type check when a run supplies types the operator was not written for, and the stateless helper supplies the bound search space and problem to the typed author override. A consumer, field or child property never names them.

Interceptor and Terminator retain `TSearchState` in these three ordinary arities because their operations transform or inspect a produced search state. Like every other operation, both receive the call's random number generator after their primary inputs at each ordinary arity. Terminator additionally provides `Terminator<TCandidate>`, the non-generic `TerminationExecutor` and matching stateless bases for termination conditions that inspect none of the operation inputs, such as elapsed time, cancellation and external operator budgets. Interceptor cannot remove `TSearchState` because it returns that type.

The topology bases `WrappingOperator` and `MultiOperator` have no reduced arities (§ 8.5).

## Inputs and executors

The stateless bases and their single-candidate bases seal the protected `CreateExecutor` hook. An operator checks its settings in `Validate` (§ 4.7). Direct static operations validate their own arguments.

A stateless operation receives everything it reads as arguments: the search space and problem at the arities that name them and, for selection and replacement, the objective at every arity. The base's executor reads them from its bound problem on each call and passes them on, so the bound problem stays their only source. An explicit executor instead holds what it reads, in its constructor.

Derive an explicit executor from its role's executor base, such as `EvaluationExecutor<TCandidate>`. Use that base at every configuration arity and for explicit wrapping and multi executors. Pass the search space or problem the executor reads to its constructor. Type the parameter to the contract the executor uses and retain it as a primary-constructor parameter or field. Name a type's sole nested executor `Executor`.

Selection and replacement executors that rank candidates read `problem.Objective` from their bound problem. To bind an operator to another fixed objective, construct a problem with that objective once in `CreateExecutor` and resolve the operator through `scope.For<TCandidate, TSearchSpace, TProblemWithObjective, TSearchState>(problemWithThatObjective)`. All operators resolved through that view use the same problem. See [execution resolution](/contributing/architecture/execution-resolution) for declaring a child's binding when its problem type differs from the parent's.

Resolve declared child operators inside `CreateExecutor`, initialize private counters and helper data in executor fields, and read run results through their configurations, such as analyzers, counters or durations. Developer guidelines § 4.3 and § 4.4 state when to retain the scope and how algorithms keep parameter-derived behavior in their execution code.

Return the most concrete accessible executor type that is useful to callers. A private nested executor is returned through its role specific executor base.

An operator that reads a value adjusted during the run resolves an `IConfigurationNode<IAdaptation>` child in `CreateExecutor` and applies it to its configured base value, as `GaussianMutator` does for `MutationStrength`. [Adaptation, failures and lifetime](/contributing/architecture/execution-resolution#adaptation-failures-and-lifetime) states how a scope resolves and shares an adaptation.

## Wrapping and multi operators

`WrappingOperator<TOperation, TCandidate>` and `MultiOperator<TOperation, TCandidate>` serve every operation. They store one child or an ordered child collection, with `ChildOperator` and `ChildOperators` configuration properties. They declare their children, so `ExecutionSignature.Supports` asks them too, and they forward candidate contracts. Their protected `CreateExecutor<TSearchSpace, TProblem, TSearchState>(scope)` constructs an executor for the run's search-space, problem and state types on every build. Their executors hold the resolved children themselves: resolve current children through the typed scope inside `CreateExecutor`, keep private data in executor fields and read run results through their configurations, such as counters or durations. Existing executors keep their original children when a new context is resolved. [Writing compositions](/extend/writing-compositions) shows the authoring pattern.

`ChoosePerItemOperator` routes through `WeightedRouter<TChoice>`. It passes a router over the resolved children to its operation's `Route`, whose routed executor assigns every item of a call with the call's random number generator. Algorithm code uses the router directly. Create it with `WeightedRouter.Create(choices)` for uniform routing or `WeightedRouter.Create(choices, weights)`, using `WeightedIndexSampler` semantics. Weights are compiled once per router. Its `Route` overloads accept either inputs or an item count, an RNG and a handler that receives one choice, its batch of inputs or item positions and the RNG for that batch. It assigns every input before handling any batch, handles the batches in choice order, skips empty batches and restores results to their original positions. Each batch gets its own fork of the RNG, keyed by the choice's position. When every input goes to the same choice, that choice receives the original inputs and the RNG itself. Each handler must return exactly the batch size. A mismatch throws `InvalidOperationException`. `ChoosePerInvocationOperator` chooses once for the whole invocation and samples its child from a `WeightedItemSampler<T>`, using the call's random number generator for the choice and the child.

Algorithms use the router to apply parameter-derived behavior in their execution code. GA, OSGA, NSGA2, ALPS and the island GA create `WeightedRouter.AtRate(mutator, mutationRate)` in their executor constructor. The router owns the resolved mutator and a null pass-through choice, so the executor retains only the router for mutation. It routes each offspring to the mutator with the rate's probability, and the algorithm mutates only that batch. Rates at most zero, negative infinity and NaN route every offspring to null. Rates at least one and positive infinity route every offspring to the mutator, which receives the original offspring. Neither extreme draws from the RNG. The algorithms pass the router the mutation fork of the step's RNG and mutate with the RNG the handler receives. Observers count only offspring routed to the configured mutator. `WeightedRouter.AtRate(rate)` supplies boolean choices for callers that need a decision, and `AppliedAtRate` remains a configuration helper for explicitly configured compositions using the same rate weights.

## Operations

A new operation consists of an executor interface, an operation type implementing `IOperation<TSelf>`, typed resolution extensions and, to be observable, an observation record and an `Invocations` source. [Defining operations](/extend/defining-operations) shows the parts. A built-in operation is defined the same way.

## Literature references

An operator with a published origin cites it in a paragraph of its type-level `<remarks>`: `Described as <original name> by <Authors> (<year>), <title>, <venue>.` Name the original operator explicitly when the class name differs, as `PartiallyMatchedCrossover` names partially mapped crossover, and say so when the operator follows a library's variant rather than the original paper. An operator that covers several original operators, through a setting such as `Positions` or a default such as `Alpha = 0.5`, cites the source of each of them. Cite only a confirmed source. Composition and infrastructure operators, and operators without a known source, carry no reference.

## Scaffolding roles and cross-cutting concerns

Coding agents are useful optional aids for the repetitive parts of operator authoring. Adding a concrete operator to an existing role is usually small work, because deriving from an existing authoring base is most of it. A new operator role is not: it brings a whole family with it, including a configuration arity ladder and an executor base, stateless bases, applicable single-candidate bases, wrapping and multi topologies, construction companions, tests and API usage specs. A new cross-cutting concern brings one role-specific adapter for every applicable role. That expansion is mechanical enough for an agent to draft and large enough to make agent assistance worthwhile.

Agent-produced code is normal contributor-owned source. Inspect and refactor it normally, review every public member as a deliberate API addition, and validate it with the compiler, analyzers, focused behavior tests and API usage specs. Point the agent at the current contracts and guidelines in addition to the closest accepted role family: all twelve current roles follow the accepted topology, but their operation inputs, applicability and lifecycle semantics still differ.

An agent will not settle a concern's semantics for you. Implement and review the concern for one representative role first, then state its lifecycle and applicability independently of that role before expanding it. Similar signatures do not prove identical semantics: duration measurement records failed calls because it updates in `finally`, while counting updates only after a successful child call. Candidate-count conveniences apply only when the role produces an appropriate candidate collection.

## Configuration and execution rules

Developer guidelines § 4 states the ownership rules for configurations, executors and run results, and [Execution resolution](/contributing/architecture/execution-resolution) states how a scope keeps and shares executors. Do not assume stateful operation calls are serialized unless the owning execution path guarantees it.

## Roslyn analyzer guardrails

The repository's Roslyn analyzers assist with common mistakes in construction hooks, configuration records and executors:

- `HLib0001` (`ChildResolutionAnalyzer`) reports a direct call of a child configuration's `CreateExecutor` or `CreateExecutionNode` hook in construction hooks, custom resolvers and deferred execution methods. Resolve the child through the scope instead. Its code fix replaces the call with the matching `Resolve` or `ResolveOperator` call of the scope and is offered only when the result compiles.
- `HLib0003` (`OperatorAuthoringAnalyzer`) reports direct mutation of configuration members outside construction, in operators, algorithms and consumer-defined roles alike. Passing a member as a `ref` or `out` argument counts as mutation, unless the called method only reads it. It has no code fix.
- `HLib0007` (`RetainedCollectionAnalyzer`) reports a configuration record that implements `IEnumerable` or stores a collection without value equality ([developer guidelines § 5.4](/contributing/developer-guidelines#§-5-4-choose-collection-types-by-ownership-and-meaning)). It has no code fix.
- `HLib0008` (`GeneratorReuseAnalyzer`) reports a random number generator that reaches two calls that may fork it ([developer guidelines § 4.20](/contributing/developer-guidelines#§-4-20-give-every-call-its-own-random-stream)). It has no code fix.

All rules belong to the `Architecture` category. `HLib0001` and `HLib0003` are errors. `HLib0007` and `HLib0008` are warnings. These diagnostics are guardrails, not a proof that every invariant is satisfied. They cannot reliably identify every indirect mutation through a referenced collection, helper object or delegate.

### Retained collections

`HLib0007` checks the properties and fields that a configuration record stores, whatever their visibility. A collection is an array or a type that implements `IEnumerable`, except `string`. It is allowed when it is a concrete type outside the `System` namespaces and implements `IEquatable<T>` of itself or of a base class:

- `ValueArray<T>`, `ValueMap<TKey, TValue>`, `ObjectiveVector` and the domain vectors such as `RealVector` and `Permutation` are allowed. `RealMatrix` is not enumerable and is not checked.
- Collection interfaces, abstract collection classes, arrays and all .NET collections are reported, including sets and dictionaries. `ImmutableArray<T>` is reported because its equality compares array references.
- A concrete collection defined by a consumer is allowed once it implements `IEquatable<T>` of itself.

The rule also checks the type arguments of nullable values, value tuples and allowed collections, so it reports `ValueArray<int[]>`. It ignores collections in delegate signatures, such as `Func<IReadOnlyList<int>>`.

The rule has these limits:

- It trusts an `IEquatable<T>` implementation and does not check that it compares the elements.
- It does not look inside other types that hold a collection, such as `System.Tuple`, or check the element type that a collection fixes itself, as in `class Samples : Series<int[]>`.
- It does not check collections stored by a base record that is no configuration.
- It does not check members typed as `object`, a type parameter or an interface that is no collection.
- It does not check computed members, configuration classes, or records that are no configurations, such as search spaces. Developer guidelines § 5.4 also covers computed members and other records, so review those manually.
- It does not run on Experimental and PythonInterop, whose projects do not reference the analyzers. It applies once code moves to the main package.

### Reused generators

`HLib0008` reports a generator that is passed to a second call that may fork it, or to one such call that repeats while the generator comes from outside the repetition. Loops repeat a call, and so do the delegates of LINQ, `Parallel`, `BatchExecution`, `WeightedRouter<TChoice>` and collection methods such as `List<T>.ForEach`. The rule does not report calls in separate branches or a variable that receives a new generator in between.

These calls may fork the generator they receive:

- Public and overridable instance methods of executors and other execution nodes, configurations and problems. The methods of the single-candidate bases that handle one candidate, such as `MutateCandidate`, only draw and do not count. A problem's `Evaluate` counts even for one candidate, because it may run nested evaluations.
- Extension methods on an execution node, a problem or an invocation.
- `IInvocation<TResult>.Proceed`, `BatchExecution` and `WeightedRouter<TChoice>`.

Plain draws and static methods such as `TournamentSelector.Select` do not count. A property named `NoRandom` as an argument does not count either, because drawing from `RandomNumberGenerator.NoRandom` fails. A second `CreateRun` with the same generator is allowed and [replays the run](/guide/execution/randomness).

To repeat the same draws on purpose, fork twice under the same key, such as `random.Fork("Pair")`. Tests that reuse a generator because its values do not matter can turn the rule off for their folder in `.editorconfig`:

```ini
[test/**.cs]
dotnet_diagnostic.HLib0008.severity = none
```

The rule has these limits:

- It checks one function at a time. It does not see that a private method, a local function, a constructor or a stored delegate passes its generator to a call that may fork it, or that two of them use the same field.
- It compares variables, not values. It does not follow a copy such as `var own = random`, an array element or two forks under the same key. It also does not report a call that receives a generator next to a call that receives one of its forks.
- It does not follow exceptions into `catch` blocks, so it misses a retry with the same generator.
- It misses a repeated call in a delegate if a branch such as `? :` is part of the delegate argument or of a later one.
- It assumes that `variable ??= call(...)` in a loop runs the call only once, also if the variable changes with the loop.
- It does not see that another function or a `finally` block assigns the variable between two calls. It reports the second call although the variable then holds a new generator.
- It does not compare conditions. It reports calls under `if (a)` and `if (!a)`, and the right side of `a?.Mutate(parents, random) ?? b.Mutate(parents, random)`.
- It reports a property that returns a new generator on each read, and a variable that holds `NoRandom`.
- It does not know whether a call forks, so it also reports a generator reused for a deterministic problem.
- It reports a call in a loop or a LINQ delegate even when a condition, `First()` or the result selector of `Aggregate` limits it to one run.
- In this repository it runs only on the core library. The other projects, tests and samples do not enable it.

## Optional parameter generation

[Declaring parameters](/extend/declaring-parameters) introduces the attribute and shows the generated code. This section states the complete rules.

Add the optional `HEAL.HeuristicLib.Analyzers` package to the project that declares the record. Use the same version as `HEAL.HeuristicLib` and set `PrivateAssets="all"` to keep the tooling local. The core package works independently, including [configuration documents](/guide/configuration/documents).

Import `HEAL.HeuristicLib` for the assembly-local `[Parameter]` attribute. A property annotation selects generation for the record. Use `[property: Parameter]` on a positional record parameter.

```csharp
public sealed partial record LocalOffset([property: Parameter] double Offset)
    : IConfigurationNode<IAdaptation>
{
    public IAdaptation CreateExecutionNode(ResolutionScope scope) =>
        new AdaptedOffset { Offset = Offset };
}
```

The generated partial declaration adds `LocalOffset.OffsetParameter`, the static `Parameters` list and `GetParameters()`. A derived record includes the base parameters first. The typed descriptor supports `LocalOffset.OffsetParameter.With(offset, 0.75)`. Generation leaves discovery unchanged. Only a separate `[Configuration("stable-id")]` declaration from `HEAL.HeuristicLib.Configuration` opts a concrete type into discovery.

Use a public or internal top-level partial record implementing `IConfigurationNode`. Mark each public init property. The generator decides each declaration by the property's declared type:

- `Parameter` for a single child configuration, also when an interface or an abstract configuration type declares the slot.
- `SettingParameter` for plain data: a concrete type that is no configuration and whose type arguments and collection elements are plain data. Numbers, strings, enums, `CountOrFraction`, `RealVector`, `TimeSpan` and a consumer's `Waypoint` record qualify, as do their nullable forms.

Generation never looks for converters. Whether a host can save and rebuild a generated setting depends on the converters of its catalog, as [advanced configuration authoring](/extend/configuration-advanced) describes.

Keep a record's declarations handwritten when a property's type could hold a configuration that a setting would hide from walks: a list or another collection of configurations, a reference list, a delegate, a type parameter, an interface or abstract type that is no configuration, `object`, or a collection without an element type. Also keep them handwritten for custom child execution or search space mappings. The generator does not inspect a type's members, so a concrete type that stores configurations in its members becomes a setting, as it would for a handwritten `Parameter`. Make such a value a configuration of its own instead.

- `HLib0009` is a generation error. It reports unsupported marked records, omitted public init annotations, property types that could hold configurations, conflicts with handwritten declarations, hidden base properties and a base that implements `IConfigurationNode.GetParameters` explicitly, which would hide the generated override.
- `HLib0004` warns when a stored member is absent from the returned parameters. It checks configuration records, structs and classes with parameter declarations, including inherited ones. Classes without declarations can represent identity-based leaves such as counters.
- `HLib0005` warns when a `GetParameters()` override omits the call to `base.GetParameters()`, unless the base declaration is abstract.

The two warnings apply independently of generation. They follow simple return expressions, collection expressions, static lists and descriptors named with `nameof`, string literals or constants of the same type. A helper that assembles a list or a method with complex control flow needs review. A computed property without storage needs no declaration. Explain any intentional omission when suppressing a warning.

## Algorithms use the explicit path

Algorithms coordinate operators and execution flow, so they always use a configuration paired with an explicitly authored executor. See [Writing algorithms](/extend/writing-algorithms) for the public authoring model.

## Related pages

- [Execution resolution](/contributing/architecture/execution-resolution) for how scopes build and share the executors an operator authors
- [Analyzers](/contributing/architecture/analyzers) for the observation records and sources of an operation
- [Operators](/guide/fundamentals/operators)
- [Operator composition](/guide/fundamentals/operator-composition)
- [Algorithm runs](/guide/execution/running-algorithms)
- [Writing algorithms](/extend/writing-algorithms)
