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

A new operation consists of an executor interface, an operation type implementing `IOperation<TSelf>`, typed resolution extensions and, to be observable, an observation record and an `Invocations` source. [Defining operations](/extend/defining-operations) shows the parts. A built-in operation is defined the same way. A capability that a composition needs is an interface the operation implements, such as `IItemOperation<TSelf>`, `ICandidateOperation<TSelf>`, `ICandidateInputOperation<TSelf>` or `IChainableOperation<TSelf>`, so that an operation of another assembly gets the same compositions.

## Literature references

An operator with a published origin cites it in a paragraph of its type-level `<remarks>`: `Described as <original name> by <Authors> (<year>), <title>, <venue>.` Name the original operator explicitly when the class name differs, as `PartiallyMatchedCrossover` names partially mapped crossover, and say so when the operator follows a library's variant rather than the original paper. An operator that covers several original operators, through a setting such as `Positions` or a default such as `Alpha = 0.5`, cites the source of each of them. Cite only a confirmed source. Composition and infrastructure operators, and operators without a known source, carry no reference.

## Scaffolding roles and cross-cutting concerns

Coding agents are useful optional aids for the repetitive parts of operator authoring. Adding a concrete operator to an existing role is usually small work, because deriving from an existing authoring base is most of it. A new operator role is not: it brings a whole family with it, including a configuration arity ladder and an executor base, stateless bases, applicable single-candidate bases, wrapping and multi topologies, construction companions, tests and API usage specs. A new cross-cutting concern brings one role-specific adapter for every applicable role. That expansion is mechanical enough for an agent to draft and large enough to make agent assistance worthwhile.

Agent-produced code is normal contributor-owned source. Inspect and refactor it normally, review every public member as a deliberate API addition, and validate it with the compiler, analyzers, focused behavior tests and API usage specs. Point the agent at the current contracts and guidelines in addition to the closest accepted role family: all nine current roles follow the accepted topology, but their operation inputs, applicability and lifecycle semantics still differ.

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
- It does not run on PythonInterop, whose project does not reference the analyzers.

### Reused generators

`HLib0008` reports a generator that is passed to a second call that may fork it, or to one such call that repeats while the generator comes from outside the repetition. Loops repeat a call, and so do the delegates of LINQ, `Parallel`, `BatchExecution`, `ConcurrentTasks`, `WeightedRouter<TChoice>` and collection methods such as `List<T>.ForEach`. The rule does not report calls in separate branches or a variable that receives a new generator in between.

These calls may fork the generator they receive:

- Public and overridable instance methods of executors and other execution nodes, configurations and problems. The methods of the single-candidate bases that handle one candidate, such as `MutateCandidate`, only draw and do not count. A problem's `Evaluate` counts even for one candidate, because it may run nested evaluations.
- Extension methods on an execution node, a problem or an invocation.
- `IInvocation<TResult>.Proceed`, `BatchExecution`, `ConcurrentTasks` and `WeightedRouter<TChoice>`.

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
- In this repository it runs only on the core library, Experimental and the test fixtures `ConfigurationConsumer` and `PackageConsumer`. The other projects, tests and samples do not enable it.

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

In the library, mark the properties with `[Parameter]` and write only the descriptors by hand that the generator does not support. A record without any generated descriptor keeps all its declarations by hand.

Use a public or internal top-level partial record implementing `IConfigurationNode`. Mark each public init property. The generator emits a `Parameter<TOwner, TValue>` for each one in source order.

- A single configuration is a child, even when the property type is an interface or an abstract configuration. So is each element of a `ValueArray` of configurations, whose element type must be a class or interface and not nullable.
- Any other value is a setting. Numbers, strings, enums, `CountOrFraction`, `RealVector`, `TimeSpan` and a consumer's `Waypoint` record qualify, as do their nullable forms. So does an interface or abstract type that is neither a configuration nor a collection, such as `IEqualityComparer<T>`. The type arguments of a concrete type or a collection, and the elements of a collection, must also be settings.
- A nullable reference type sets `IsNullable = true` on its descriptor, as does a reference type in code without nullable annotations. Setting any other reference parameter to null by path is an error. Handwritten descriptors must set the property themselves.
- A delegate can create configurations that walks do not see. A substitution that does not find its target therefore names the delegate, and a run does not report an analyzer that was never placed.
- A value typed by a type parameter, or a collection of such values, is a setting whose descriptor sets `StopsWalk = true`. Walks then neither enter nor report it, even when the type closes over a configuration or a delegate, and a catalog describes it as a setting. Without a constraint to a configuration, the owner cannot resolve the value as a child. `object` is a setting for the same reason.
- Only a handwritten descriptor can set `StopsWalk` for another type, such as a delegate that never creates configurations or a collection without an element type.

Generation never looks for converters. Whether a host can save and rebuild a generated setting depends on the converters of its catalog, as [advanced configuration authoring](/extend/configuration-advanced) describes.

Declare a descriptor by hand for a custom child execution or search space mapping, for a list of references as a `ReferenceParameter`, and for a `ValueArray<IConfigurationNode>`, whose type does not show whether it holds children or references. Children typed by a type parameter need one too, even when a constraint names a configuration. Other collections of configurations, such as arrays and `IReadOnlyList<T>`, cannot hold children. Use a `ValueArray`.

On an open generic type, a catalog reads only the types of the descriptors and not `StopsWalk`. This matters only for a property whose own type is a configuration or a `ValueArray` of configurations. The catalog describes it as a child or a list of children until the type is closed.

Mark the property with `[Parameter]` as well. The generator then uses the record's public static property `<Name>Parameter` instead of writing its own. The list keeps the order of the properties. It is built on first use, because C# does not define the order of static initializers between the parts of a type. This needs C# 14. A static initializer of the same type must not read the list.

The generator does not inspect a type's members or the implementations of an interface. A value that stores configurations in its members therefore becomes a setting, as it would for a handwritten `Parameter`. Make such a value a configuration of its own instead.

- `HLib0009` is a generation error. It reports unsupported marked records, omitted public init annotations, property types that could hold configurations, handwritten descriptors that are not public, public descriptors that belong to no marked property, handwritten `Parameters` or `GetParameters()`, hidden base properties and a base that implements `IConfigurationNode.GetParameters` explicitly, which would hide the generated override.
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
