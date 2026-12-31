# Developer guidelines

This is the canonical implementation and architecture guide for HeuristicLib contributors. It turns the [design goals](/contributing/design-goals) into rules for code, public APIs and repository changes.

Use the [Glossary](/reference/glossary) for terminology and `AGENTS.md` for repository workflow. Topic documentation owns public contracts and examples.

Cite a section as `§ 4` and a rule as `§ 4.2`. Rule numbers are stable. Add rules at the end of their section and do not reuse removed numbers.

<PageLookup label="Jump to a rule" example="Try 4.3 or immutability" />

## Documentation roles

Each steering document has one responsibility:

| Document                                                   | Responsibility                                                                                      |
| ---------------------------------------------------------- | --------------------------------------------------------------------------------------------------- |
| [Requirements](/contributing/requirements)                 | What the library must support and which capability boundaries matter                                |
| [Design goals and principles](/contributing/design-goals)  | Which durable qualities the resulting library should have                                           |
| [Developer guidelines](/contributing/developer-guidelines) | How contributors implement those requirements and goals                                             |
| [Glossary](/reference/glossary)                            | Which terminology is canonical                                                                      |
| GitHub Issues                                              | Concrete problems, feature requests and design repairs, with the decisions belonging to that work   |
| `AGENTS.md`                                                | How contributors navigate and validate the repository and which design changes agents discuss first |

Topic pages must not become alternative policy documents.

User-facing documentation describes current behavior and contracts. Describe how the library works without announcing that it "now" works that way.

## § 1 Project posture

### § 1.1 Treat alpha APIs as provisional

- Backward compatibility is not currently a design goal.
- Existing code and APIs are evidence, not permanent commitments.
- Replace a weak API when a materially stronger design is available instead of adding compatibility around the weak design.
- A requested public rename, move or removal migrates every in-repository caller, including tests, samples and documentation snippets, and adds no `[Obsolete]` shims, forwarding members or `[TypeForwardedTo]`.
- Every change must solve a concrete problem. Alpha status does not justify arbitrary churn.
- Current folders, assemblies, namespaces and packages are provisional. Do not treat them as the final architecture.

## § 2 Making design changes

### § 2.1 Start with the user problem

1. State the concrete problem.
2. Compare meaningful alternatives, including the smallest change within the existing design and the simplest coherent design if it differs.
3. Show the chosen tradeoffs through representative usage.
4. State the concepts each alternative adds and removes.
5. Prefer designs that make intended usage obvious and misuse difficult.
6. Update implementation, tests, API usage specs and documentation together.

### § 2.2 Establish important user flows with executable specs

Use executable API usage specs for important user flows. Keep them small and representative.

### § 2.3 Require every pattern to have a concrete responsibility

Every pattern needs a concrete responsibility. This includes streaming, explicit runs, configuration and execution separation, builders and helper base classes.

### § 2.4 Review changes for overall code health

Evaluate requirements and correctness, readability, architecture, relevant security risks and performance. A change should improve overall code health without requiring perfection or unrelated cleanup.

- Check findings against the actual callers, contracts and tests. Cite the affected code, the relevant requirement or principle and the practical consequence.
- For a structural concern, describe a simpler alternative and its tradeoffs. Consider deletion, inlining and consolidation as well as extraction. Explain whether complexity disappears or merely moves.
- Judge simplicity by the concepts, ownership rules and coordination a reader or extension author must understand. Line counts, file sizes and repeated syntax are inspection signals, not automatic reasons to split or generalize.
- Distinguish required fixes from optional suggestions, and problems introduced by the change from pre-existing concerns. Do not invent findings. No material concern is a valid conclusion.
- Justify useful abstractions as well as questioning unnecessary ones. A pattern name or a SOLID label alone is not evidence that a design is better.

### § 2.5 Express new scenarios with existing mechanisms

Write a new scenario with the existing configuration nodes and rules before proposing a mechanism. Propose one only when the scenario cannot reasonably be expressed that way, and state which existing mechanism it makes redundant. A concept that users must learn needs that justification too, and removing a concept is the better outcome (§ 2.1, § 3.1).

- Add behavior through configuration nodes. A convenience produces nodes and does not behave differently from them. Do not add a new way to change an executor after construction.
- Let the executor graph follow from the configuration graph and the problem. Do not add a dependency on anything else, such as attachment order, request context or global registration, without a recorded decision.
- Treat a new guard or ordering rule as a sign of temporal coupling. Try to remove the coupling before adding the check. Validating configured values remains the responsibility § 4.7 describes.

## § 3 Architecture and responsibility boundaries

### § 3.1 Keep responsibilities explicit and concepts coherent

- Keep responsibility boundaries clear.
- Prefer a small number of coherent concepts over parallel abstractions with overlapping semantics.
- Keep abstractions small and explicit.
- Prefer strong static typing, explicit invariants and compile time safety to conventions or late runtime checks.
- Make invalid states unrepresentable where practical.
- Keep dependencies such as randomness, cancellation, time, scheduling, caches and execution context explicit.
- Avoid ambient state, unnecessary runtime machinery, global registries and opaque indirection.
- Describe architecture through responsibilities, not source layout.
- Optimize public APIs for human users first with clear naming, predictable contracts and visible costs.

### § 3.2 Keep the conceptual core independent of authoring conveniences

Builders, factories, extensions and helper bases may support the conceptual core. They must not define it.

### § 3.3 Treat consumer-provided types as first class

An operator, operator role, algorithm, representation, search space, problem or invariant declared in a consumer's
assembly participates on the same terms as one shipped in the package. Shipping first is not a privilege, and there
is no tier of built-in types that mechanisms serve better.

The failure mode is a mechanism that **enumerates** the built-in cases: a base class implementing the built-in roles'
interfaces, a switch over the known representations, a registry seeded with the package's own types. Each works for what it
lists and silently demotes everything else into a second tier a consumer cannot join without editing the library.
Reach a type through what that type declares about itself, not through a list of types the library happens to know.

The following settled decisions rest on this rule.

- Invariant checking keys on whether a contract is declared, never on which role an operator fills. A role added by
  a consumer participates unchanged, and a role whose output is not a candidate simply never declares one.
- Operator recommendation resolution keys on `IRecommends<TOperator>`, never on a list of known roles. A consumer
  defined role participates by using its own role contract as `TOperator`.
- `TryCreateRecommendedOperator` returns `true` with a fresh, nonnull operator when the source recommends one in its
  current state. It returns `false` with `null` to decline, which lets resolution continue to the next source.
- `Problem<TSelf, TCandidate, TSearchSpace>` does not implement recommendation interfaces for built-in roles. A base
  class naming them would supply those roles permanently while a consumer's role still required separate treatment.
  Problems and search spaces implement only the recommendations they make. See
  [Algorithms](/guide/fundamentals/algorithms#use-operator-recommendations).

Built-in components follow the same rule from the other side. A built-in operator, wrapper, analyzer or clock uses only
members that an external author can use the same way, which is why `OperationInfo.For`, `RunResults.TimeProvider`,
`BestSoFarAnalyzer.Evaluations` and `RankAnalyzer.Genealogy` are public. An automatic path has no capability the explicit
one lacks: whatever `CreateRun` or `Substitute` places for an analyzer, a caller can place by hand with the same result.
When a built-in component needs an internal member, make that member public or change the design.

### § 3.4 Separate membership, invariants and recommendations

A search space describes which candidates belong to it and which invariants all its members satisfy. Split search
space types when membership or data exposed to operators differ. Do not split a search space only to make different
operators appear suitable for different problems over the same candidates.

Use operator contracts to state whether an operator accepts the search space's members and keeps its outputs inside
the space. Use problem and search space recommendations to suggest suitable starting operators. A recommendation is
not a compatibility restriction and an operator omitted from the recommendations remains a valid experiment.

`IsSubspaceOf` describes candidate membership only. Do not use it as a substitute for operator contracts or
recommendations.

### § 3.5 Keep dependencies within their layers

Follow the [layering rules](/contributing/architecture/layering) when adding or moving types. Assign a type by its
responsibility, including where a namespace contains both contracts and implementations, and keep dependencies directed
from higher layers to lower ones. Treat configuration and executor as phases within those responsibilities.

### § 3.6 Apply clean code values with judgment

Use these values when designing, implementing and reviewing code. Each must explain a concrete responsibility, invariant or cost in HeuristicLib. They do not authorize changes to accepted contracts or require a particular number of classes, interfaces or patterns.

| Value                                                    | Application in HeuristicLib                                                                                                                                                                                                                 |
| -------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| KISS and YAGNI                                           | Prefer the simplest coherent design that meets the requirements. Add abstractions and extension points for demonstrated needs or required capability boundaries. Explain what knowledge or coordination they remove.                        |
| DRY                                                      | Give each semantic rule one owner. Similar syntax alone does not justify combining behavior that changes for different reasons.                                                                                                             |
| Single responsibility and cohesion                       | Keep behavior that changes for the same reasons together. Separate independent policies and state lifetimes without fragmenting cohesive behavior into trivial types.                                                                       |
| Separation of concerns and abstraction levels            | Keep composition and resolution distinct from operation behavior. Make orchestration readable without forcing every small operation into another helper.                                                                                    |
| Composition and substitution                             | Prefer composition for independently varying behavior. Use inheritance when subtypes preserve the behavioral contract, including preconditions, results, ownership, ordering and failure semantics.                                         |
| Dependency inversion                                     | Keep dependencies explicit and directed according to § 3.5. Introduce an interface when it provides a meaningful policy or substitution boundary, rather than one interface per class.                                                      |
| Interface segregation                                    | Require only capabilities a client needs. An external operation should not implement unrelated candidate or problem contracts.                                                                                                              |
| Open/closed and external extensibility                   | Extend through declared contracts, with consumer-provided types participating as § 3.3 requires. Do not enumerate built-in cases in shared mechanisms. This does not prevent deliberate alpha API changes under § 1.1.                      |
| Information hiding and least astonishment                | Expose necessary capabilities and predictable costs, defaults and side effects. Keep construction details and private execution state behind the responsible boundary.                                                                      |
| Tell, don't ask and the Law of Demeter                   | Put invariant-preserving behavior with its owner and avoid callers navigating another object's internals. Value-oriented candidate and search-state data remains appropriate. Do not add forwarding layers merely to shorten access chains. |
| Component orientation and implementation reflects design | Give components coherent contracts and explicit dependencies. Organize code by the existing responsibility layers. A framework pattern or folder layout is not a design goal by itself.                                                     |

### § 3.7 Introspect through declarations, not reflection

Avoid reflection in library logic and tests. A walk over a configuration graph reads the declared parameters through
`GetParameters`, and a question about a configuration is a member it answers, such as `Supports`. The declared parameter
walk is not reflection. Comparing types with `typeof` and `IsAssignableTo` is ordinary type checking. Reflection that
only words an exception message is acceptable. Architecture and arity tests read source through the Roslyn compilation
the architecture tests build, and reading assembly references from metadata remains acceptable. A check that must see
undeclared members belongs in a Roslyn analyzer, because only source shows what a declaration omits.

The configuration integration layer may use reflection for discovery and construction. A host selects the assemblies
to inspect and filters the types that opt in with `[Configuration]`. Bind a document through that catalog. Use the same
declared parameters for generated and handwritten configurations. Keep reflection out of traversal, validation,
substitution and execution.

## § 4 Configuration and execution ownership

See [execution resolution](/contributing/architecture/execution-resolution) for executor construction, state sharing and contextual node binding.

### § 4.1 Separate reusable configurations from executors

Configurations own immutable settings, child configurations and analyzers. Executors own private mutable data. Share an executor explicitly with `Sharing`. Analyzer results belong to one run. Invocation-local values stay in the operation or iterator. Never store mutable execution data on a configuration.

### § 4.2 Keep execution data out of search states

Search states are public progress values. Do not use them to carry private counters, caches or other execution data.

### § 4.3 Resolve declared children through the resolution scope

A configuration's construction hook receives a resolution scope: `CreateExecutor` is typed to the run for operators and algorithms, while `CreateExecutionNode` builds other execution nodes. Resolve children through it and pass them to the executor. Retain a scope only for delayed child construction. To keep one executor for a configuration across several uses, share it with `Sharing` on the node whose lifetime it should follow rather than caching executors yourself. Do not add another scope abstraction or call a child's hook directly.

Algorithms resolve only their configured parameters and create no operators of their own. Keep those parameters as supplied. Behavior derived from a parameter, such as a mutation rate, belongs in the algorithm's execution code. Independent operators doing real work must be parameters so observations and budgets can see them.

A configuration an algorithm builds itself is not a declared child, so substitutions do not reach it, and analysis or budgets placed by the user miss its work. This is an authoring guideline, not a rule enforced by the resolver. A wrapper holds the configuration it wraps as a declared child. Supply concrete runtime dependencies through the wrapper's properties and pass them to its executor. Keep run-result lookup and child resolution in configuration hooks.

Constructing a node never changes the rules for its siblings. A `CreateExecutor` hook resolves its children and builds its executor. It does not change how the scope builds any other configuration. Behavior around a configuration is a wrapper in the configuration graph, so it affects only the configuration it holds and is visible before resolution begins. The one scope change during construction is `Share`, which changes only how long an executor lives and fails for a configuration that the scope or a scope below it has already resolved.

### § 4.4 Expose one construction hook

Every configuration that resolves into an execution node exposes one construction hook, which resolution calls for every build. A strategy without run data, such as a criterion or an aggregator, has none, and the executor calls it directly. Operation-parameterized operators expose `CreateExecutor<TSearchSpace, TProblem, TSearchState>(scope)`, which builds an executor for the operation and run types. Algorithms expose `CreateExecutor<TSearchSpace, TProblem>(scope)` with a scope typed to the run and their search state. A consumer-defined role implements `IConfigurationNode<TExecutionNode>.CreateExecutionNode(ResolutionScope)`. Private data belongs to executor fields. Use `Sharing` to share executors and `scope.Results.Result(configuration)` to read run results. Do not add a second initializer per operation, role-named alternatives or a competing public entry.

Operator authoring bases own the public entry. Fixed-signature leaves override protected `CreateExecutor` with a scope typed to their candidate, search space, problem and search state. Generic compositions override the protected run-generic `CreateExecutor` and resolve current children through its typed scope. Transparent generic wrappers return `scope.ResolveOperator(ChildOperator)` or wrap that resolved child with `TOperation.Wrap<TCandidate, TSearchState, TWrapper>(childOperator, wrapper)`. Their canonical configuration properties are `ChildOperator` and `ChildOperators`.

A hook resolves each child into a local variable named after its property, in the order the children must be built, and then passes the variables to the executor constructor. Only a hook that does nothing but return one resolved child returns the resolution directly.

Algorithm authoring bases own the public entry and expose one protected `CreateExecutor`: run-generic for agnostic algorithms, typed to the declared search space and problem for bound ones. A wrapping algorithm resolves its `ChildAlgorithm` through the scope and builds its executor around the result, using the same executor interface for the child and result.

### § 4.5 Keep construction entry points semantically equivalent

Keep public constructors as the direct path. Add `Create` for generic inference and a fluent extension when its receiver becomes a child configuration. All paths construct the same configuration.

### § 4.6 Give each configuration setting one input path

A setting has one input path.

- Required values are constructor parameters without defaults. A setting that callers should name may be a `required` `init` property instead.
- Optional values are `init` properties with defaults. Do not also put them in the constructor.
- Every configuration property is `{ get; init; }` so `with` can vary it.
- Executor children and run data are `{ get; }` because executors are not reconfigured.

### § 4.7 Let each configuration check its own settings

Retain configuration values unchanged during construction and `with`. Check them in `IConfigurationNode.Validate`, which the authoring bases expose as a protected hook:

- Check the configuration's own settings: single values, relations between them, and their fit to the search space and problem. Children have their own hook. Do not repeat the check in `CreateExecutor`.
- Report only the failure tier of § 6.2.
- Report through the `ValidationContext` and do not throw, so that one validation lists everything to change. Pass the parameter whose value has to change.
- Skip a check that needs the problem or search space when the context does not know it.
- Call `base.Validate(context)` first in an override.

Analyzers and small value types may check their own values at creation, because the validation before a run does not reach them.

Validation calls the hook for every declared configuration before a run starts. Resolution calls it again right before it builds a configuration, so `CreateExecutor` only runs with valid settings, also for a direct resolution, a child created during the run and a run created with `validate: false`. A rejection at that point leaves the scope usable unless another configuration was being built.

A composition that runs a child on another problem states `ChildExecution` on the child's parameter, also when the other problem has the types of its own. Validation otherwise checks the child against the run's problem and search space.

`Supports` decides from types alone whether a configuration fits a run, and bound bases check it before calling the construction hook. A wrapper rejects an operation it cannot serve in its constructor, or in `CreateExecutor` before it resolves the child. A construction failure ends the scope tree while retaining published results.

Analyzer result creation must not depend on a requesting executor or its children. Its `CreateExecutionNode` receives a root `ResolutionScope`. Recorders receive only `RunResults`. Clock readings are run results created by clocks in the root scope and obtained through `results.Result(clock)`. Failed creation publishes no result. A later lookup can retry. A failure during executor construction ends the scope tree, while published results remain readable.

### § 4.8 Represent configured behavior with value strategies

Configurations are data: by convention they compare by value and can be serialized. Represent configured behavior with a strategy interface or an abstract base record whose implementations are immutable values.

Derive the strategy interface or abstract base record from `IConfigurationNode`, as `IImprovementCriterion`, `IObjectiveVectorAggregator` and `TraceRetention` do. Its implementations then declare their settings, catalogs offer them for the slot and documents store them, also when they come from another assembly. An executor calls the strategy directly, so it needs no execution node.

A configuration may hold a delegate or another live object, such as a host callback. It is not forbidden, but the configuration then leaves the convention: it cannot be serialized, nor can any graph that contains it. Its equality depends on the delegate's method and target. And captured state is not part of the configuration. Whether that matters is the author's decision, and many users never serialize a configuration. Document such a type as holding a runtime value, and link the [user-facing explanation](/guide/fundamentals/configurations#configurations-that-hold-delegates).

Library configurations hold runtime values only when there is a technical need, such as Python interoperability, and are listed below. Construction hooks and other machinery that only runs over configurations, and is not stored on them, may use delegates.

Library configurations that hold runtime values:

- Analyzers that `Trace`, `Aggregate` and `Observing` create may retain value functions and runtime callbacks, including Python callbacks, and `CreateRun` or `Substitute` may place them in a configuration. The source of a role of your own retains the function that places its wrapper, and a trace over it reaches that function.
- `HeuristicLib.PythonInterop` operators such as `VisualizationCallbackEvaluator` hold Python-facing callbacks.
- `EpochClock` in `HeuristicLib.Experimental` holds its live dynamic problem, so a configuration holding it is not serializable.
- `CancellationTokenTerminator` holds a cancellation token.
- `FuncBestKnownObjectiveProvider` in `HeuristicLib.Experimental` holds a delegate that supplies the best-known objective vector.
- `DynamicRacingAlgorithm` and `DelegatingRacingStateMerger` in `HeuristicLib.Experimental` hold delegates that build, inspect and merge contenders.

### § 4.9 Use records only for value semantics

Use a record only when structural equality is the contract. Use a class for a carrier that holds identity bearing dependencies such as an RNG, executor or registry. Analyzers use reference identity, including when compared as properties of configuration records. Record copies retain those references.

### § 4.10 Validate operation inputs before side effects

Do not add null checks for non-nullable reference parameters or properties. Trust their declared nullability contract.

Validate problem, search space and operation inputs in the role method before random draws, state changes or substantial work. Configuration checks belong in `Validate` (§ 4.7).

### § 4.11 Expose configuration and hide execution machinery

Configurations expose their settings and child configurations. Wrapping and multi bases own `ChildOperator` and `ChildOperators` or role specific equivalents.

Executors keep resolved children and machinery private or protected. Use nested operator only for descendants at any depth.

### § 4.12 Keep executor dependencies explicit

Use the role's executor base at every configuration arity, such as the candidate-only `MutationExecutor<TCandidate>`. Keep the search space, problem and other runtime dependencies the executor reads in its own constructor parameters or fields. The configuration arity determines the contracts available during construction. Executors for wrapping and multi operators also derive from the role's executor base. Only an executor serving several operations of one configuration implements their interfaces directly, because a class has one base. A concrete executor is a `private sealed class Executor` nested in its configuration. Only the authoring bases are public executor types. The `WrappingOperator` and `MultiOperator` configuration bases have no executor counterparts of their own. Their hooks resolve current children and pass them to the executor.

### § 4.13 Give each child slot one public name

A child slot has one public name.

- Use the wrapping or multi base when a child has no role beyond being a child. Do not add an alias for its canonical property.
- Derive from the role base when children have distinct responsibilities. Declare and resolve each child by its role, as `SelectorForRemaining`, `FemaleSelector` and `MaleSelector` do.
- Name a constructor argument after the slot it initializes, such as `childOperators` for `ChildOperators`, so configuration documents match it by the slot's public name. `[ConfigurationArgument]` remains for external configurations whose arguments keep names of their own.

### § 4.14 Choose an operator base by execution ownership

Choose an authoring base by ownership. See [Operator implementation](/contributing/architecture/operator-implementation).

- Use a stateless base for configuration data without mutable run data.
- Author an executor for private mutable fields, child executors or custom execution structure.
- Use a single-candidate base when each item of a batch is processed independently.
- Keep mutable data in executors or run results. Configurations contain no live result or executor.
- Coordinate concurrent access across every executor sharing a resource. An executor local lock cannot protect a shared resource.

Stateless leaf bases hide executor construction. There is no automatic disposal contract.

### § 4.15 Keep single-candidate batching explicit and deterministic

A single-candidate base seals the batch operation and exposes `int MaxDegreeOfParallelism`. Fork each item RNG from its batch position so the degree of parallelism does not change results. `SingleCandidateMutator` is the reference.

### § 4.16 Keep operator scaffolding out of the build

Operator scaffolding remains checked in source. Do not add source generators, IDE actions or scaffolding commands for operator families. Coding agents may prepare ordinary source. Review, test and maintain it like handwritten code.

For ordinary configuration properties, authors may opt into [typed parameter generation](/contributing/architecture/operator-implementation#optional-parameter-generation)
with `[Parameter]` on a partial record. This generates only parameter declarations. A second generator copies the summaries of configurations and their settings into the assembly as [help texts](/extend/configuration#explain-the-component-and-its-inputs). Keep construction hooks, executors,
child mappings and other execution behavior in source. Choosing generation and opting into external discovery are independent.

### § 4.17 Give algorithms explicit executors

Algorithms use a configuration paired with an explicitly authored executor. Private data belongs to executor fields and shared executors require explicit `Sharing`. Child operators and interceptors bind per construction. Active iterators retain their children, RNG forks, progress, timers and resources across pause/resume. See [Algorithms](/guide/fundamentals/algorithms).

Iterative algorithms build an `IterativeAlgorithmExecutor<TSearchState>` in their protected `CreateExecutor`. Both configuration bases declare that return type, so an iterative algorithm cannot return an executor that skips its interceptor. The bound iterative base derives from the bound `Algorithm` base and declares its own `Interceptor`. The hook resolves the optional interceptor and other declared children through its scope and passes them to the executor constructor. Derived algorithm authors own this wiring. The executor base applies the interceptor in its iteration loop. Bound bases check run-type compatibility before calling the hook.

### § 4.18 Treat Roslyn analyzers as guardrails

Roslyn analyzers catch recognizable mistakes. They do not prove ownership invariants.

### § 4.19 Keep role execution contracts role specific

Role executors expose their named operation, such as `Mutate`, `Cross`, `Select` or `Evaluate`. Do not add a generic invocation path, shared problem context carrier or generic bridge between role methods.

Matching signatures do not satisfy another nominal role. `IOperator<TOperation, TCandidate>` selects an operation through its `IOperation<TSelf>`. It does not change executor-interface membership. An operation's static `Wrap` connects its named method to `IInvocationWrapper` during executor construction, and its static `IsExecutor` lets resolution check an executor without a `Type`. Each wrapping executor passes a call to its struct wrapper as the operation's private `Invocation` struct, an `IInvocation<TResult>`. Its `Random` is the call's random number generator, `Proceed(executor, random)` calls the named method, optionally on another executor of the same operation, or with another random number generator, and `CountCandidateWork` supplies the operation's counting rule. A wrapper that needs the problem reads the typed `scope.Problem` in its own `CreateExecutor` and retains it in its wrapper struct or executor. Generic invocation wrappers reach no other call argument, except the candidates of a call: `ICandidateInputOperation<TSelf>.WrapCandidates` passes them to an `ICandidateInvocationWrapper<TCandidate>`, as an `ICandidateInvocation<TCandidate, TResult>` that the same `Invocation` struct implements. A typed wrapper of one operation receives every argument. Keep `Proceed` without a default interface implementation, which would box the invocation on every call. `IOperation<TSelf>.SupportsCandidateWork` defaults to false and the invocation's `CountCandidateWork` defaults to throwing. An operation without candidate work implements neither, and one with candidate work implements both, so `CountCandidateWork` does not box where it is used. Routing a call's items is a capability of an item operation, not of its invocation: `IItemOperation<TSelf>.Route` returns a routed executor. No invocation method is added to executor interfaces.

A wrapping executor derives from `WrappingExecutor<TExecutor, TWrapper>`. A routed executor derives from `RoutingExecutor<TExecutor>`.

### § 4.20 Give every call its own random stream

Never pass one RNG to two calls that may fork it. This covers operator calls, child algorithm runs and problem evaluations. Single-candidate bases fork the RNG they receive by batch position, so two calls with the same RNG draw the same numbers.

- Fork once per call by the operator's property name, such as `random.Fork(nameof(Crossover))`. Fork again by the call's index when an operator is called several times.
- Do not draw a value to derive the fork key. Drawing changes the parent's state and fails with `RandomNumberGenerator.NoRandom`.
- A call that is the only one may receive the RNG itself.
- Code that only draws may keep using one RNG.
- To repeat the same draws on purpose, fork twice under the same key. The equal keys show the intent.

The [`HLib0008` analyzer](/contributing/architecture/operator-implementation#reused-generators) reports a reuse within one method. Check generators that pass through other methods, copies, fields and stored delegates manually.

[Give every operator call its own generator](/extend/writing-algorithms#random-streams) shows the pattern.

### § 4.21 Cancel by throwing

The token passed to a run cancels it. Ending a search with a valid result is the job of a terminator. [Stop, pause or cancel a run](/guide/execution/running-algorithms#stop-pause-or-cancel-a-run) defines the terms.

- Read `scope.CancellationToken` when the executor is built. Do not add a token parameter to operation methods.
- Check the token with `ThrowIfCancellationRequested()`, also in `Try` methods. Returning early hides whether the work was finished.
- Use `IsCancellationRequested` only where the answer is the result, as in `CancellationTokenTerminator`, or to clean up before throwing.
- Do not catch `OperationCanceledException` to return a partial result.
- A canceled executor gives no guarantee about its state and needs no rollback.
- A method that receives a token passes it on. CA2016 reports a forgotten token as an error. Write `CancellationToken.None` only where no token exists or where the work must not be canceled. The rule does not see a token that an executor holds in a field.
- A problem that evaluates on another problem passes the token on. A delegate that runs an algorithm, such as the score of a `Tunable`, receives the token as well.

## § 5 Immutability and collection ownership

### § 5.1 Treat candidates as immutable values

Any type used as `TCandidate` must behave as an immutable value.

- Operators must not mutate parent candidates in place.
- Mutation and crossover may create new candidates but must not change existing candidates.
- Search spaces, problems and algorithms should be designed around immutable candidate flow.

### § 5.2 Snapshot retained collections

Accept finite ordered inputs as `IReadOnlyList<T>`. Snapshot retained inputs with `ToValueArray()` and expose them as `ValueArray<T>`. Caller changes must not affect the owner.

Use `IReadOnlyList<T>` for transient batches and `IEnumerable<T>` for lazy sequences. Return mutable collections only for intentional mutation or ownership transfer.

### § 5.3 Apply immutability contracts to retained elements

Snapshots retain element references. Each element must satisfy its own mutability contract.

### § 5.4 Choose collection types by ownership and meaning

Choose collection types by meaning and ownership.

| Situation                                              | Type                                                  |
| ------------------------------------------------------ | ----------------------------------------------------- |
| Collection retained by a configuration or value object | `ValueArray<T>`                                       |
| Parameter accepting a finite ordered collection        | `IReadOnlyList<T>`, snapshotted with `ToValueArray()` |
| Mathematical coordinates with broadcasting             | `RealVector`, `IntegerVector`, `BoolVector`           |
| Matrix of real numbers                                 | `RealMatrix`                                          |
| Data with any element type and number of dimensions    | `NDArray<T>`, which has no arithmetic                 |
| Transient batch inside one operation, never retained   | `IReadOnlyList<T>`                                    |
| Collection held by an executor                         | `ImmutableArray<T>`                                   |
| Lazy or sequence oriented API                          | `IEnumerable<T>`                                      |

A record never implements `IEnumerable`, generic or not: a record is a value, not a sequence.

A record has value semantics, so what it holds has value semantics too, and its declared type says so. A sequence in a record's stored state or in any of its instance properties, positional, stored or computed, is typed as a concrete type with ordered structural equality: `ValueArray<T>`, `NDArray<T>`, `RealMatrix`, or a domain vector such as `RealVector`, `IntegerVector`, `BoolVector`, `Permutation` or `ObjectiveVector`. It is never typed as an interface such as `IEnumerable<double>` or `IReadOnlyList<T>`, whose equality is unknown. Method parameters, method returns and static members follow the general collection guidance. A record may keep private lookup caches derived from its value members when it defines its equality over those value members only, and it does not hand those caches out mutably.

This member rule covers every public or protected record and every record whose equality, hashing or serialization is used. A private or internal record that nothing compares, hashes or serializes and that only carries values as a named tuple is exempt. Executors keep `ImmutableArray<T>`. Experimental code may keep arrays and mutable data in records until it is promoted (§ 9.6). The BBoB test-function data does.

The [`HLib0007` analyzer](/contributing/architecture/operator-implementation#retained-collections) checks the stored members of configuration records. Review computed members and other records manually.

### § 5.5 Construct value arrays without accidental nesting

Use `ValueArray.Create(a, b, c)` or a collection expression for elements. A single list argument becomes one element, so use `items.ToValueArray()` to snapshot a sequence. Use `ValueArray.FromOwnedArray(array)` only when the caller transfers ownership and will not mutate the array.

- An `ImmutableArray<T>` converts implicitly.

### § 5.6 Treat the default value array as empty

The default `ValueArray<T>` is empty. Do not check `IsDefault` or normalize it. Use `Count`, not `Length`.

### § 5.7 Do not shadow inherited child collections

Do not redeclare an inherited child collection with `new`. It changes generated record equality. Give a distinct child role its own name instead.

## § 6 Validation and numeric behavior

### § 6.1 Treat nullable annotations as contracts

- Do not add runtime null checks for nonnullable parameters, properties or collection elements.
- Handle null when a type is explicitly nullable or code operates at an untyped external boundary.
- Do not defend against deliberate contract bypasses such as `null!`, disabled nullable analysis or reflection.
- Validate `ImmutableArray<T>.IsDefault` only when the API gives it meaning. `ValueArray<T>` needs no such check.

### § 6.2 Give every setting value a behavior in one of three tiers

A setting is a value an operator or algorithm configuration holds, such as a rate, a factor, a count or a limit. Sort each setting's values into three tiers:

1. **Intended range.** The values the operator or algorithm was designed for. Run the documented behavior.
2. **Arguable range.** Values outside the intended range for which one behavior follows from the formula, from IEEE arithmetic or from the nearest intended value. Run that behavior instead of throwing. A negative rate never applies, `IteratedOperator` with zero iterations returns its input unchanged, a negative `CachingEvaluator` size limit caches nothing, and `NonUniformMutator` past its last iteration keeps the zero step of the schedule's end.
3. **Failure range.** Values for which no behavior can be determined, because the operation would have no result or the definition it implements does not exist there. Reject them in `Validate` (§ 4.7), so that a run never starts with them. `RetryOperator.MaximumAttempts` and `RepeatingEvaluator.Repetitions` below one, a nonpositive concurrency limit and a tree depth the search space cannot hold are in this tier.

Prefer the arguable range to the failure range, so that an experiment or a schedule can push a setting past its usual range without crashing the run. Preserve unusual floating point values when IEEE behavior gives them stable meaning, and do not reject or clamp them by convention. § 6.3 lists the shared semantics for rates, weights and bounds.

Document the intended range in `<summary>` and the arguable range in `<remarks>` (§ 8.2). When the behavior differs from the cited literature, say so in `<remarks>`.

Operation arguments and execution state, such as a requested count, an index or the candidates passed in, are not settings. They keep ordinary argument validation.

### § 6.3 Apply the documented unusual numeric semantics

Apply these semantics consistently:

- Threshold rates below zero, negative infinity and `NaN` mean never. Rates above one and positive infinity mean always.
- Empty weights mean uniform selection. Positive finite weights participate proportionally. Zero, negative values, negative infinity and `NaN` mean never.
- Positive infinity overrides finite weights. Choose uniformly among multiple positive infinities. If nothing is selectable, choose uniformly among all entries.
- Do not shift finite weights by their minimum. Weights express ratios, and shifting `[1, 3]` to `[0, 2]` would incorrectly make the first entry impossible.
- Negative normal sigma mirrors samples around the mean. `NaN` propagates and infinities follow IEEE arithmetic.
- Bounded integer conversion maps `NaN` to zero before clamping, positive infinity to the maximum and negative infinity to the minimum.
- Uniform bounds with `high <= low` return `low` without a random draw. Apply this per coordinate and still validate dimensions.

### § 6.4 Keep configured values visible

Configuration properties expose supplied values, not normalized substitutes. Internal execution data may use an equivalent optimized form.

### § 6.5 Validate before dangerous or wasteful work

Validate a violation that could:

- Consume random draws or change state before failing.
- Produce a structurally invalid candidate or configuration.
- Cause unsafe indexing, invalid allocation, nontermination or corruption.
- Waste substantial computation before failing.
- Break an essential relationship such as compatible dimensions or matching operator and weight counts.

### § 6.6 Trust the algorithm's candidate validity contract

Operators may assume that algorithm supplied candidates are valid for the algorithm's search space. Do not repeat candidate dimension, permutation content or matching dimension checks.

Direct calls with invalid candidates may fail later or produce undefined results. Continue to validate independent inputs such as broadcastable parameter dimensions.

### § 6.7 Avoid redundant validation and normalization

Do not validate only to replace an immediate exception or normalize values unless normalization is the operation. Validate configuration invariants once under § 4.7. Public methods may validate inputs once, then call a trusted private implementation.

### § 6.8 Keep debug and release behavior equivalent

Debug and release builds must behave the same. Do not use debug only validation or `Debug.Assert` in library code. Enforce invariants through types or normal runtime checks.

### § 6.9 Pair a public validation guard with a boolean check

Offer a public `ThrowIf…` guard together with a boolean check, such as `ThrowIfInvalidBounds` and `AreValidBounds`, so that callers can branch without using exceptions as control flow. Implement the rule once and let both use it.

## § 7 Performance and deterministic execution

### § 7.1 Treat hot path cost as part of the design

Treat operator and evaluation cost as part of the design. See [Performance as a design constraint](/contributing/design-goals#performance-as-a-design-constraint).

- Avoid unnecessary allocation, boxing, delegate creation, context object construction and interface indirection in operator and evaluation paths.
- Shared paths must remain cheap enough for lightweight operators such as `InversionMutator`.
- Keep straightforward code until measurement shows a cost.
- Remove an abstraction whose machinery outweighs the behavior it centralizes.
- Keep results independent of workers, partitions, scheduling, concurrency limits and CPU core count. Assign random sequences by logical item or key as described in [Randomness](/guide/execution/randomness).

### § 7.2 Compare a performance risk with a revision

When a change presents a performance risk or is made for speed, compare it with the revision it starts from, as [Compare performance](/contributing/performance-comparison) describes. Put the report in the pull request when it supports a decision.

- Do not commit measured times or compare them between machines or sessions.
- Keep a workload written for a single change local. Commit one only for a hot path that later changes are likely to affect.
- CI only checks that every workload runs. Failing a build because of times needs a separate accepted decision.
- Keep an exact allocation guarantee in a unit test.

## § 8 Public API design

### § 8.1 Design APIs for intended use

Make intended use easy and misuse difficult.

- Use descriptive names. Documentation does not excuse an unclear API.
- Public authoring bases expose required constructors, state and modules as `protected`, not `private protected`. Otherwise do not present the type as an authoring base.
- Keep related abstractions and operator roles structurally consistent.
- Make defaults, side effects and potentially expensive behavior visible.
- Do not give a nullable operator slot a non-null default. `null` would then mean both "not supplied, use the default" and "deliberately absent", and a caller could no longer express the second. Either the slot stays nullable and absence is its default, or it becomes non-nullable with a no-op implementation as the default, such as an identity interceptor. A nullable _parameter_ on a factory is unaffected: it means "not supplied" for a slot that cannot itself be null.
- Return the most concrete accessible type useful to callers.
- Add capability interfaces only for concrete use cases.
- Do not add marker interfaces without behavior or a concrete static typing requirement.
- Do not preserve unclear overloads or bases for symmetry.
- Prefer `init` properties with defaults for optional settings, especially booleans or multiple independent options, consistent with § 4.6. Where a non-configuration type validates an optional argument in its constructor, use a single constructor with default parameters rather than adding constructor overloads. Reserve constructor overloads for distinct input types.
- Add a self type parameter only when a consumer needs the exact derived type, as fluent experiment composition does. Do not add one for symmetry.
- Seal completed composition policies. Keep topology and authoring bases open.

### § 8.2 Present the ordinary XML contract first

Put the ordinary contract and expected range in `<summary>`. Put unusual values and edge cases in `<remarks>`.

An invariant contract states something narrower, and the two must not be conflated. The range in a contract is the range in which a **guarantee holds**, not the range that is a good choice. A blend crossover with an alpha above one is a legitimate setting that widens the search. What it stops doing is keeping candidates inside the bounds the search space states. A mutation rate of `0.9` is unusual advice and breaks no invariant, so it stays prose and never reaches a contract. Keep judgement about good values in `<summary>`, and keep guarantee ranges in the contract member, so a contract does not accumulate opinions.

Where a parameter carries both, its documentation points at the member that defines the contract instead of restating the threshold. The condition is then written once, in the executable place, and prose cannot drift away from it.

### § 8.3 Use variance only when substitution is meaningful

- `TCandidate` is invariant throughout the public API. It identifies the exact shared representation.
- Operator executors bind the search space and problem at construction. Their interfaces omit those type parameters. General operators compose with specific problems through the authoring bases' run-type checks.
- A returned type parameter cannot be contravariant. This makes `TSearchState` contravariant on `ITerminationExecutor` but invariant on `IInterceptionExecutor`.
- Other domain parameters use variance only for a concrete substitution requirement and use a domain specific name.
- Sonar S3246 is disabled because permitted positions alone do not establish meaningful substitution.

### § 8.4 Reduce role arity through the authoring hierarchy

Reduced arities let authors omit operation inputs they do not use. Keep each role family consistent.

The ladder is also where the search space and problem type arguments legitimately live. They have left the role
contract `IOperator<TOperation, TCandidate>`, but an authoring base that reads a search space or a problem still
names it, deliberately, for two reasons. The base performs the type check, bridging the authored member into the
candidate-only contract and reporting a mismatch when a run supplies types the operator was not written for, so the
pair costs the author two type arguments and costs every consumer none. And a stateless operator's code lives on
the configuration, not on an executor of its own, so it needs those values in scope where it is written. Erasing
them from the authoring layer would force stateless operators to grow an executor purely to carry types, which is the
boilerplate this ladder exists to remove.

- A reduced configuration base derives from the next fuller configuration base.
- A reduced stateless base derives from the reduced configuration base. At the candidate-only arity it is its own executor, except for selection and replacement, whose base builds a private executor holding the problem to read its objective. The single-candidate bases build a private executor at every arity, which holds the cancellation token.

### § 8.5 Reduce only arities that describe operation inputs

Reduce type arguments consumed by the operator's own code. Do not reduce type arguments that describe an owned child slot.

| Base                                                    | Reduced arities | Why                                    |
| ------------------------------------------------------- | :-------------: | -------------------------------------- |
| `StatelessMutator`, `Mutator`, `SingleCandidateMutator` |       Yes       | Type arguments describe operation data |
| `WrappingOperator`, `MultiOperator`                     |       No        | Type arguments describe child slots    |

Keep topology type arguments open so their children determine them. Reduced arities are authoring conveniences, not separate contracts: a role contract names only the candidate, and every rung of the ladder reaches it through the bridge described in § 8.4.

### § 8.6 Provide type inference helpers when values supply the types

Do not make callers spell generic arguments available values can determine.

- Put public constructors on the configuration type.
- Put `Create(...)`, `For(problem, ...)` and `For(algorithm, ...)` on a static companion named after the type.
- Use `Create(...)` when the caller supplies the required collaborators and they determine the type arguments. Use `For(anchor, ...)` when an anchor value supplies the type arguments and may recommend omitted collaborators.
- A recommendation based `For(...)` resolves explicit values first, then the documented recommendation sources in order. It throws `InvalidOperationException` during construction and names every required parameter left unresolved.
- Get each required operator through `OperatorRecommendationResolution`, generic in that operator's role contract. The algorithm lists its own required parameters. Shared recommendation machinery must not group or enumerate operator roles.
- A `Create(...)` or `For(...)` must be able to return a complete configuration. Accept every configurable member as a parameter, required in `Create` and optional in `For`, so a caller is never left finishing a partly configured result. `with` changes a configuration that already exists. It is not the way to complete one the factory could not build.
- Anchor a `For(...)` that also takes optional operators on an invariant parameter type. A covariant anchor such as `IProblem<TCandidate, out TSearchSpace>` contributes only a lower bound, so an operator declared at a reduced arity widens the inferred search space and fails against constraints the caller never named. An invariant anchor contributes an exact bound, fixing the type from the anchor alone.
- Treat a `For(...)` argument as a type witness unless the contract says it is retained.
- Add a fluent extension only when its receiver becomes part of the configuration.
- Put fluent methods in `<Type>Extensions`. A concern specific helper such as `AppliedAtRate` may use its own companion.
- Keep direct construction when no value can supply the types.
- Prove intended inference with API usage specs. Use architecture tests or analyzers only where each fits under § 10.1.

### § 8.7 Keep operator parameter groups in a common order

Order an operation executor's parameters as primary inputs followed by the RNG, including termination and external operations. Bind the problem and the cancellation token during construction through the typed scope. The executor retains what it needs. Stateless author overrides retain primary inputs, RNG, search space and problem, omitting context groups at reduced authoring arities. Lower level inputs that replace a search space occupy its position.

Generic types and methods that name an operation put it first: `TOperation, TCandidate, TSearchSpace, TProblem, TSearchState, ...`, omitting parameters that do not apply. Keep managed `TState` last. Apply this order across operator contracts, operations, authoring bases, compositions, wrappers and resolution methods. For example, use `IOperator<Mutation, RealVector>`. Families without an operation parameter retain their established order.

### § 8.8 Expose direct static implementations when the operation needs one

Expose a direct static implementation when the candidate or genotype does not already own the operation.

- Do not add a static method that only forwards to the candidate or genotype.
- Name the static method for the operation, such as `Create`, `Mutate`, `Cross`, `Select` or `Evaluate`. Let the executor method delegate to it.
- Provide one core overload that accepts the direct inputs needed by the operation.
- Use search space overloads as thin adapters unless the search space is the true dependency.
- Order adapters before the core overload and delegate inward.
- Validate at the public boundary. Use a trusted private implementation to avoid repeated checks.
- Put the static method on the operator, not in a separate class beside it. Do not collect shared logic in a class named `Helper` or `Utils`.
- An operator may call another operator's public static methods, but not its internal ones (§ 3.3). `RoundedBlendAlphaBetaCrossover`, for example, uses `BlendAlphaBetaCrossover.BlendEnds`.

### § 8.9 Group extensions by user facing concern

Group extensions by user concern, not target type alone. Give observation, counting, duration, budget, factory and conversion helpers separate classes. Use concern names, such as `OperatorDurationExtensions`.

Write extensions as extension blocks, never as classic extension methods. A call that states type arguments lists those of the block before those of the method. To keep an order such as the operation first under § 8.7, declare every type parameter up to the last one the block needs on the block, even those only the method uses. Put an extension class in the file of the type it extends unless it is large enough to warrant its own file.

Folders may group implementations without forcing a public namespace. Keep implementation wrappers private or internal unless callers need their concrete type.

### § 8.10 Build random APIs in layers

Build random APIs from one source of base random values.

1. RNG methods provide base random values.
2. Scalar helpers build on them.
3. Typed output helpers build domain values from scalar helpers.
4. Search space helpers forward configuration to typed output helpers.
5. Creator operators add only operator level guarantees.
6. Type factory aliases forward to the RNG helpers.

Use concept first scalar names such as `NextDouble` and target first output names such as `NextRealVectorUniform`. Do not add a competing distribution layer for the same sampling behavior.

### § 8.11 Let an API surface scale per role, never over hidden axes

Each operation supplies one invocation over its named method. General wrappers reuse `TOperation.Wrap` and `IInvocationWrapper`. Do not add another matrix per wrapper or run signature. Candidate-work semantics are supplied by the invocation (§ 4.19) and evaluated only by wrappers needing that metric. Do not add operation or invocation members for retry, timing, counting or other individual behaviors. Per-item choice uses an item operation's `Route`, a wrapper that splits or compares candidates uses `WrapCandidates`, and a per-invocation choice uses the invocation's `Random` and `Proceed`.

Duplicating a member once per operator role is acceptable. Adding a role is a deliberate act, its author writes the
role's members once from an obvious template, and no existing role is disturbed. The resolve family
(`Resolve`, `ResolveOptional`, `TryResolve`), the observation sources beside each operation and named configuration wrappers all have this shape.

What is not acceptable is a surface that multiplies over an axis the role's author does not know exists, so that
adding one role silently obliges members for every value of some other dimension. Before adding a per-role member,
name the axes it varies over and check that a role author can enumerate all of them.

Two receivers for the same operation are not a second axis when one is defined in terms of the other.
`scope.Resolve<TCandidate, TSearchSpace, TProblem>(config)` is canonical — the scope is generic-less and cannot
infer the triple. `typed.Resolve(config)` goes through a `ResolutionScope` that already knows the triple, infers
everything and relays to the canonical form. One mechanism, two spellings. Keep both.

Whatever the declaration count, the call site stays minimal: `typed.Resolve(config)` or
`typed.TryResolve(config, out var executor, out var reason)`, with nothing the caller is forced to supply to make inference work.
An overload that exists so a type argument can be inferred is justified. One that exists only so a call site reads
differently needs a separate argument.

### § 8.12 Name a method for what it returns, not for what it looks like

`With*` is the record convention: same type, changed slot, nothing mutated. Reserve it for exactly that.

A method that returns a **different type wrapping the receiver** is named as a past participle describing the result,
because an adjective cannot be misread as a command to modify the receiver: `algorithm.TerminatedBy(terminator)`,
`evaluator.Cached(keySelector)`, `refiner.CheckedForImprovement()`, `mutator.AppliedAtRate(0.3)`,
`algorithm.LimitedToCandidates(evaluator, 100_000)`. `ga.TerminatedBy(t)` is not a genetic algorithm any
more, and the name should not suggest otherwise.

A method that **mutates the receiver** is named with an imperative verb, such as `scope.Share(configuration)`, and never
with `With*`, even when it returns the receiver for chaining. A fluent chain is not evidence that a value is being built,
so the name has to carry that distinction on its own.

This was applied across the library after `With*` was found covering three different semantics at once, one of which
genuinely modified its receiver while reading exactly like the other two.

A configuration that is not yet a run names its execution methods with `Run`: algorithms and experiments offer
`RunStreaming`, `RunToCompletion` and `RunToCompletionAsync`, and experiments also offer `RunAsTasks`, which returns one task per trial. Each is exactly
`CreateRun(…)` followed by the run's method. A run uses the bare verb: `Stream`, `Complete`, `CompleteAsync`, and
`StartTrials`, which returns before the trials finish.

### § 8.13 Name a contract member for the question it answers

Prefer a member name that reads as the predicate at the call site: `invariant.Holds(candidate)`,
`exactCount.Implies(minimumCount)`, `contract.Ensures(invariant)`. Avoid names that state a mechanism
(`IsSatisfiedBy`) or a term of art the reader must look up (`Entails`) where a plain word carries the same meaning.

Name an interface for what it is about, not only for its role in a system: `ICandidateInvariant<TCandidate>` says
which thing the invariant constrains, and `IOperatorContract<TCandidate>` says whose contract it is. Verify the verb
covers every implementer: `Ensures` includes creators that establish an invariant as well as operators that preserve it.

### § 8.14 Say item for a split call and candidate for the candidates

A name says item when it belongs to splitting or routing a call, which any item operation can use, such as `IItemOperation<TSelf>` and `ChoosePerItemOperator`. A name says candidate when it is about candidates themselves: an operation's candidate inputs and outputs (`SingleCandidateMutator`, `MutateCandidate`), candidate work (`SupportsCandidateWork`, `CountCandidateWork`, `CountingCandidates`, `LimitedToCandidates`). Rate helpers such as `AppliedAtRate` return `ChoosePerItemOperator` for an item operation and describe each operation's own unit in their documentation, such as each parent, parent group or candidate.

An item does not always yield a candidate: evaluation yields an objective vector for each candidate, and a crossover item is a group of parents. That is why a name that works for every item operation says item.

## § 9 Documentation and source organization

### § 9.1 Document nonobvious public contracts

Add XML documentation for a nonobvious contract, invariant, lifecycle, failure, algorithm detail or usage constraint, and for the components of the catalog. Elsewhere, prefer a clear name and signature.

- Give every type with `[Configuration]` and every setting and child that it declares a summary, also when it is brief. Catalogs show these texts to users who do not see the C# API. Say what the value means and its expected range, without starting with "Gets", refer to other settings with `<see cref="..."/>` and put implementation detail in `<remarks>`. A test checks that no catalog entry lacks a text.
- Otherwise, do not add summaries that only repeat a type, member or parameter name.
- Put design rationale and examples in `docs`.
- Do not add XML documentation to tests.

### § 9.2 Keep policy and public documentation in their assigned documents

- Use glossary terms instead of ad hoc alternatives.
- Keep public behavioral explanations in topic documentation.
- Keep contributor implementation rules in this document.

### § 9.3 Name types for what binds them, place them by what they are

Name a type for the narrowest domain or representation that binds it. Use genotype names for types that work with any problem over that genotype. Use domain names for types that require one problem.

The first of these that applies decides the namespace of a type:

1. It serves one special purpose: `Configuration`, `Experiments`, `MachineLearning`, `Numerics`, `Random` for random engines and key combiners, `Execution` for executor contracts, resolution and the run result types `IRunResult` and `RunResults`, or `Interop.*` for an external library.
2. It is a general base class for users' own components: `Operators`, `Algorithms`, `Problems`, `Representations` or `Analysis`. Contracts and helpers that only authors of such components need are there too, such as `IAdaptation` and `OperatorContractVerification` in `Operators`. `Analysis` also holds the observation records and sources that custom analyzers build on.
3. It belongs to one choice: the problem domain first, then the kind of algorithm, then the representation. Intended use decides, not current callers, so `TournamentSelector` is in `Evolutionary`. A base bound to one representation, such as `RealVectorProblem`, is in that representation's namespace, and an operator that requires one problem is in that problem's, as `NumericParameterFittingRefiner` is in `SymbolicRegression`. The same holds for analysis: `GenealogyAnalyzer` is in `Evolutionary`.
4. It observes, counts, times, analyzes or stops any run: the main namespace, `HEAL.HeuristicLib`. This includes quality curves, counters, clocks, terminators and their combinations, `TerminatedBy` and the budgets. An extensive, specialized analysis gets a namespace of its own.
5. It is built from other operators or algorithms: `Composition`.
6. Otherwise it is in the main namespace.

The main namespace is for programs that combine ready-made components. A type belongs there when such a program names it, receives it or reads it, when its extension methods should be available without another import, or when every kind of custom component needs it, as with `Parameter`. Make a type `internal` when only the library uses it, such as the binder behind `ConfigurationCatalog`. A configuration that a document can hold is public, because catalogs discover only public types, such as `EveryNthRetention` behind `TraceRetention.EveryNth`. When a public type fits none of these, reconsider rules 1 to 5.

Name a role-specific configuration interface for its role, without a `Node` suffix. `IOperator<Mutation, TCandidate>`, `IAlgorithm<TCandidate>` and `IClock` are configuration nodes by deriving from `IConfigurationNode`, and the `IConfigurationNode` interfaces are the only configuration interfaces named for the graph concept.

Number every member of a numbered group, starting at 1: `SearchSpace1` and `SearchSpace2`, not `SearchSpace` and `SearchSpace2`.

### § 9.4 Allow authoring dependencies required by construction

An authoring type may depend on a search space even when the candidate representation does not. Construction may require this dependency. Do not weaken the authoring API to remove it.

For example, `ExpressionDraft` takes an `ExpressionTreeSearchSpace` to resolve symbols while building, even though `ExpressionTree` itself does not depend on a search space.

### § 9.5 Match namespaces and folders to user choices

A program imports the main namespace and one namespace for each choice it makes: the algorithm, the representation and the problem.

- Give a choice one namespace. Do not split it into small public namespaces that a user has to import together.
- The main namespace, the base class namespaces and `Execution` do not depend on a choice or on `Composition`. They may use `Numerics`, `Random` and the configuration attributes. In the main namespace, only the files in `Analysis` and `Observation` use the `Analysis` namespace, counters or timers.
- Keep base classes out of the main namespace, so users see `IOperator` without `Operator` next to it.
- The first source folder is a concept, such as `Algorithms`, `Operators`, `Representations` or `Problems`, and holds everything about it. Its own files are in the main namespace.
- A choice has a folder in its concept, and the concept is not part of the namespace: `Representations/RealVectors` is `HEAL.HeuristicLib.RealVectors`. Base classes for users' own components are in the concept's `BaseClasses` folder: `Operators/BaseClasses` is `HEAL.HeuristicLib.Operators`.
- `Execution` and `Numerics` hold only the namespace of the same name. `Problems/MachineLearning` holds the data, predictors and metrics that learning problems share. `Composition` is one namespace with a folder in `Algorithms` and one in `Operators`. In `Configuration`, the files for configuration nodes, parameters and validation are in the main namespace, and `Documents` and `Declarations` are in the `Configuration` namespace. `Random/Engines` is the `Random` namespace.
- Every other folder only sorts files: `Representations/RealVectors/Mutators/GaussianMutator.cs` is in `HEAL.HeuristicLib.RealVectors`, and `Operators/Terminators` is in the main namespace.
- Only `Interop.*`, `TestFunctions.BBoB`, `Numerics.AutomaticDifferentiation`, `Numerics.LeastSquares` and `Legacy`, for code awaiting removal, have a second namespace level.
- Keep sorting folders optional and shallow. Folders for operator roles, such as `Creators` and `Mutators`, have the same names everywhere.
- `Observation` and `Analysis/BaseClasses/Observation` hold the counters, timers and observations that operators of a choice may use, and `Configuration/Declarations` holds the attributes that every layer may use. The architecture tests rely on these folders.
- Experimental follows the same rules and shares the core namespaces. PythonInterop is one namespace. Test projects use the same folders as the source they test, without `BaseClasses`.
- `SourceFolders` in the architecture tests lists every folder that has its own namespace or layer, so adding one is a deliberate act. The tests compare the listed namespaces with the source. `IDE0130` stays off because it cannot express these rules.
- Keep project roots free of source files.

### § 9.6 Keep package placement deliberate

A component belongs in the main package when its responsibility is part of the standard HeuristicLib toolkit, its current contract is coherent and complete, its important behavior is tested and its dependencies are suitable for ordinary users.

A component belongs in Experimental when it has a real use case but its public model or semantics remain unsettled, it is a research workflow with limited validation, it is retained legacy code or it depends on another experimental component.

Do not move empty implementations, inaccessible results or known unbounded defects to Experimental. Remove them, make them internal or complete them first.

Promote a feature from Experimental only when its responsibility belongs in the standard toolkit, its central API has no expected replacement, its ownership rules match this guide, its advertised behavior is complete, its normal setup has an API usage spec and its important failure behavior has unit tests. Promotion must not force unrelated experimental concepts or unsuitable dependencies into the main package.

The main package must never reference Experimental. Experimental may reference the main package.

### § 9.7 Keep XML documentation verifiable by the build

`Directory.Build.props` sets `GenerateDocumentationFile`, so the compiler parses every `///` block and resolves every
`cref`. The generated XML file ships in the NuGet package for consumer IntelliSense, but the checks are the reason the
flag is on.

A documentation comment that states something false about the code is an error. A comment that is merely missing is not.

- Errors: CS1570, CS1571, CS1572, CS1574, CS1580, CS1584, CS1587, CS1710 and CS1711. These report badly formed XML, an
  unresolvable or malformed `cref`, a `param` or `typeparam` tag naming something that does not exist or naming it
  twice, and a comment placed on an element that cannot carry one.
- Warnings: CS1573 and CS1712, which report a tag that is absent rather than one that is wrong.
- CS1591 is suppressed. It reports documentation coverage, which § 9.1 deliberately does not require.
- Add a diagnostic to the error list only when it reports a comment that contradicts the code.

An incremental build does not re-emit these diagnostics, so verification needs a clean build.

### § 9.8 Use consistent Markdown emphasis

Use `_italic text_` for emphasis and `**bold text**` for strong emphasis, following the repository's Prettier output. Code spans, fenced code and literal underscores retain their original meaning. Let Prettier choose an alternative delimiter only when necessary to preserve nested or intraword emphasis.

### § 9.9 Keep an interface beside its primary implementation

An interface with one primary implementation shares a file with that implementation, and the file is named after the implementation, as `IQuadraticAssignmentProblemData` sits in `QuadraticAssignmentProblemData.cs`. An interface with several implementations of equal standing keeps a file of its own.

Question an interface that has a single implementation and will likely keep it. A concrete need justifies it, such as an external implementation, a test double or a variance requirement. Without one, the class alone is the contract. This is a reason to reconsider new interfaces, not to remove published ones: a public interface ships in the package, and removing it needs its own decision.

### § 9.10 Cite the literature a page describes

A documentation page cites its source when it describes a published algorithm, operator or test problem, or relies on a published result. A page about using the API needs no citation, and neither does a mention by name alone.

- Cite the original publication of a method. Add a standard textbook only where it helps, such as for a method without one clear original.
- Cite in the text by author and year, in the author–date style also known as Harvard style, as `(Bean, 1994)` or `Bean (1994)`. Name one or two authors and write `et al.` for three or more. Add a locator where it helps, as in `(Hansen, 2016, Table 1)`, and separate several sources with semicolons.
- In a catalog table, give each row's source in a `Source` column, as `Bean (1994)`.
- End the page with a `## References` section that lists each cited source once, ordered by the authors' surnames and then the year.
- Write each entry as `Surname, I. I. and Surname, I. I. (Year). Title in sentence case. Venue Volume(Issue), first–last.` Name every author. Link the title to its DOI, or to a stable publisher or archive page when there is none.
- Name the publisher of a book, including a book that contains a chapter, but not of a journal or proceedings. Give an article number in place of pages when the venue numbers articles instead of pages.
- Keep a title in its original language. Transliterate a title in another script and add its English translation in brackets.
- Use the same entry on every page that cites a source. Search the documentation for an existing entry before writing one.
- Check each entry against the DOI record or the publisher's page: authors, title, venue, year, pages and DOI. Leave out a source you cannot verify.
- Cite the literature only. Where the library differs from the cited source, say so beside the citation.

`CitationDocumentationSpecs` checks the pages outside Contributing: every citation names exactly one entry, every entry is cited, the list is sorted and ends the page, and a source has the same entry on every page. It cannot check the bibliographic data.

XML documentation has no reference list. It names the source in `<remarks>` as `Described as … by Author (Year), Title, Venue.`

| Kind             | Entry                                                                                                                                                                                                                                                       |
| ---------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Journal article  | `Bean, J. C. (1994). [Genetic algorithms and random keys for sequencing and optimization](https://doi.org/10.1287/ijoc.6.2.154). ORSA Journal on Computing 6(2), 154–160.`                                                                                  |
| Conference paper | `Hornby, G. S. (2006). [ALPS: The age-layered population structure for reducing the problem of premature convergence](https://doi.org/10.1145/1143997.1144142). Proceedings of the 8th Annual Conference on Genetic and Evolutionary Computation, 815–822.` |
| Chapter          | `Syswerda, G. (1991). Schedule optimization using genetic algorithms. In Davis, L. (ed.), Handbook of genetic algorithms, Van Nostrand Reinhold, 332–349.`                                                                                                  |
| Book             | `Koza, J. R. (1992). Genetic programming: On the programming of computers by means of natural selection. MIT Press.`                                                                                                                                        |
| Thesis or report | `De Jong, K. A. (1975). An analysis of the behavior of a class of genetic adaptive systems. PhD thesis, University of Michigan.`                                                                                                                            |
| Preprint         | `Hansen, N. (2016). [The CMA evolution strategy: A tutorial](https://arxiv.org/abs/1604.00772). arXiv:1604.00772.`                                                                                                                                          |

## § 10 Enforcement and implementation style

### § 10.1 Match each rule to its enforcement mechanism

- Use the type system and API shape for invariants that can be made unrepresentable.
- Use unit tests for local behavior and domain invariants.
- Use API usage specs for intended public syntax and type inference.
- Use Roslyn analyzers and code fixes for recognizable source mistakes.
- Use architecture tests for assembly wide relationships and cross cutting public type rules.
- Use documentation for rules that require judgment.

### § 10.2 Follow repository validation and test placement guidance

Follow `test/README.md` for test placement and validation order, and `AGENTS.md` for validation commands.

### § 10.3 Use block bodies for methods

Give methods a block body. Use an expression body only for a trivial member that fits on one line, such as a forwarding call or a property getter. A body that spans several lines is a block, even when it only forwards. IDE0021 enforces block bodies for constructors. Review other methods manually.

### § 10.4 Keep diagnostic exceptions narrow

Fix diagnostics instead of suppressing them. For an intentional local exception with a standard ID, use a narrow `#pragma warning disable` and `#pragma warning restore` pair.

Reserve `.editorconfig` severity changes for repository wide policy. Keep vendor specific suppressions in personal IDE settings.

### § 10.5 Prefer LINQ and foreach until a measurement favors a loop

Use LINQ and `foreach` for readability. Write a manual `for` loop or a hand-written copy only on a hot path where a measurement of time and allocations against the clear version shows a material gain (§ 7.1). Report the numbers.

### § 10.6 Check for null with a type pattern or is not null

Do not write `x is { } y`. Bind a nullable value with a type pattern, such as `SizeLimit is long limit`. For a reference, use `x is not null` or bind it with a type pattern, such as `context.Problem is IProblem problem`.

### § 10.7 Limit style changes to touched code

Bring a member in line with § 10.3, § 10.5, § 10.6 and § 10.9 when a change edits it. Leave other members alone, also in the same file.

Only a pull request that changes nothing but style may go through the whole repository. Give it one commit per rule and keep behavior, API and documentation changes out of it.

### § 10.8 Prefer LINQ method chains to query syntax

Prefer LINQ method chains such as `items.Where(item => item.IsValid).Select(item => item.Name)`. Check this manually during review.

### § 10.9 Break long lines the same way everywhere

Keep a line of C# within 140 characters. Shorten an existing longer line only when a change edits it.

- Keep the closing `)` on the line of the last parameter or argument.
- Give each `where` clause a line of its own.
- Start a wrapped line with the `.` of the next call, and with the `?` or `:` of a conditional expression.

```csharp
public static IReadOnlyList<ObjectiveVector> EvaluateFinite<TCandidate, TSearchSpace>(
    IProblem<TCandidate, TSearchSpace> problem, IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
    where TCandidate : notnull
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    var worst = problem.Objective.Worst;
    return problem.Evaluate(candidates, random)
        .Select(vector => vector.All(double.IsFinite)
            ? vector
            : worst)
        .ToArray();
}
```

No formatter enforces these breaks. Check them during review.
