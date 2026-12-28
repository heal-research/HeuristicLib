# Execution nodes

Use this page to decide where a value lives and how long it survives. Start with [configurations](/guide/fundamentals/configurations) for the caller’s view or [execution resolution](/contributing/architecture/execution-resolution) for scope lookup.

| Concept          | Responsibility                                                                                                |
| ---------------- | ------------------------------------------------------------------------------------------------------------- |
| Configuration    | Settings, declared children, analyzers and a construction hook.                                               |
| Execution node   | A runtime object created by a configuration and held by a scope.                                              |
| Executor         | Typed operations, private fields and resolved child references.                                               |
| Analyzer         | Immutable configuration that creates one result per run and names the substitutions that place its collector. |
| Run result       | An `IRunResult` execution node, such as an analyzer result or counter accumulator.                            |
| Resolution scope | Constructing execution nodes with contextual children and run results.                                        |

## Ownership

Configurations describe reusable settings, child configurations and analyzers. Executors own private mutable fields and the child executors they call. `IExecutionNode` covers executors, adaptations and run results. Invocation-local values stay in the operation or iterator, and a configuration never stores mutable execution data.

Run results belong to the run, not to an executor. Analyzers, counters and durations create them, and configurations read them through `scope.Results.Result(configuration)`. Reusing an analyzer across runs creates independent results. Reusing a wrapper of your own may intentionally retain its caller-owned runtime dependencies.

| Lifetime           | Example                              | Owner                        |
| ------------------ | ------------------------------------ | ---------------------------- |
| One call           | Previous state while iterating       | Local variable or iterator   |
| Resolved executor  | Cursor in a predefined creator       | Executor in the owning scope |
| Entire run         | Best-so-far curve across cycle turns | Root run results             |
| Reused across runs | Population size and operator choices | Immutable configuration      |

## Construction hooks

Every configuration that has an execution node exposes one construction hook, which resolution calls for every build. A value strategy, such as an `IImprovementCriterion`, has none: the executor holds it and calls it directly. Operators and algorithms build their executors in a typed `CreateExecutor`. Other nodes, such as adaptations, clocks and consumer-defined roles, implement `IConfigurationNode<TExecutionNode>.CreateExecutionNode(ResolutionScope)`. The hook resolves each child through its scope, passes it to the node it builds and initializes private counters, cursors and adaptation values on that node, so repeated construction of one configuration creates independent private data. Construction may be deferred: a cycle retains the scope its hook received and, during each turn, resolves its inner algorithms in a new child scope of it, so construction always goes through a scope and never through a child's hook. The rules are developer guidelines § 4.3 and § 4.4, and [Operator implementation](/contributing/architecture/operator-implementation) covers the authoring paths for operators. Algorithms always author an executor (§ 4.17).

A configured wrapper is an ordinary configuration that declares the configuration it wraps as its child. It checks the run in `Supports`, resolves the child through its scope and receives its other runtime dependencies through its properties. `Substitute` and analyzers place wrappers in a new configuration before resolution: [Substitution and ordering](/contributing/architecture/execution-resolution#substitution-and-ordering) describes the rewrite and [Observation boundaries](/contributing/architecture/analyzers#observation-boundaries) the wrappers that observe.

## Next

[Execution resolution](/contributing/architecture/execution-resolution) describes scopes, sharing, ordering, adaptation, failure and lifetime rules. [Operator implementation](/contributing/architecture/operator-implementation) shows authoring examples.
