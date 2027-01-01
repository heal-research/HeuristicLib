# Configurations

Use one algorithm as the starting point for several experiments. You can change a setting, replace an operator wherever it occurs, or attach a counter to a single run.

An algorithm and its operators are immutable **configurations**. A run builds [executors](/guide/#configurations-and-executors) from them. If you already have a working algorithm, jump to [changing a configuration](#change-the-configuration) or [sharing executors](#sharing-executors).

In C#, use configuration records directly for most work, including parameter studies. Change individual settings with `with` expressions or use substitution to replace a shared operator throughout a graph.

You can add [discovery and persistence](/guide/configuration/) when you need to list available operators at runtime, [save an existing graph](/guide/configuration/persistence) or exchange configurations with another application.

## The configuration graph

A configuration holds child configurations. A genetic algorithm holds its creator, crossover, mutator, selector and evaluator. A cycle holds the algorithms it repeats. Together they form the **configuration graph** below the algorithm you pass to a run.

Graph identity follows references. Two `GaussianMutator` records with identical settings can compare equal yet occupy distinct nodes. `Counter` and `Duration` compare by reference even with identical settings.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-graph{csharp}

[Declared parameters](/extend/declaring-parameters) define the graph. Each parameter’s `GetChildren` reports the nodes it holds. A configuration without parameters is a leaf.

## Declared parameters

A typed parameter such as `GeneticAlgorithm<RealVector>.PopulationSizeParameter` reads a setting with `Get`. `With` returns a modified copy.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-parameters{csharp}

`GetParameters()` lists every declared parameter of a configuration. Each reports its `Name` and `ValueType` and returns its value for an owner with `GetValue`. Experiments use the same declared parameters when they vary a setting across runs ([Experiments](/guide/execution/experiments)).

## Settings by path {#settings-by-path}

Use `with` for known C# properties. For names supplied as data, follow a path from the root, such as `Mutator.MutationStrength` or `Algorithms[1].PopulationSize`.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-parameter-paths{csharp}

C# code that varies a nested setting in an experiment can compose the same path from descriptors instead. `Then` continues from the configuration a slot holds to one of its parameters, and `At` selects a list entry:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-composed-parameter-paths{csharp}

Composed paths produce the same `Text` and labels as strings. The compiler checks slot and value types. `VaryBy` checks values on construction. Applying the path checks that the actual child declares the next descriptor.

Continue with a name instead of a descriptor when any configuration with a parameter of that name will do. Several mutators declare their own `Positions`, and this path fits each of them:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-parameter-path-names{csharp}

### Choose a path form

| Form           | What it checks                                                                                                   |
| -------------- | ---------------------------------------------------------------------------------------------------------------- |
| Descriptor     | `descriptor.With(configuration, value)` checks the value type at compile time.                                   |
| Composed path  | Typed segments preserve the declared value type. Applying the path checks the actual configuration in each slot. |
| Name or string | `ParameterPath.Parse` creates an untyped path. Applying it checks names and values at runtime.                   |

`VaryBy` accepts all three forms. Read and write a parsed path with `GetValue` and `WithValue`. A missing name throws `ArgumentException` and lists the parameters available at that point.

Set a nullable parameter, such as `Refiner` or `MaximumGenerations`, to null to clear it. Setting any other parameter, such as `Mutator` or `Selector`, to null throws `ArgumentException`.

### Inspect shared settings

`GetParameterValues()` returns the path, descriptor and value of each reachable parameter. A shared configuration appears under the first path that reaches it. `WithParameterValue` updates **every reference** to that configuration in the returned graph, just like a [substitution](#rewriting-a-graph-with-substitute).

::: details Numeric values from JSON or Python

A numeric conversion succeeds when converting back gives the original number.

| Destination | Accepted examples    | Rejected example                        |
| ----------- | -------------------- | --------------------------------------- |
| `int`       | `20L`, `20.0`, `20m` | `20.5`                                  |
| `float`     | The double `0.5`     | The double `0.1`, which loses precision |

A `double` accepts `1` or `0.5m`. Only `float` and `double` accept NaN and infinity. A `CountOrFraction` interprets an integer as a count and a real number as a fraction, so `1` and `1.0` differ. The setting defines the fraction: for `Positions` it is a [probability per position](/guide/fundamentals/operators#choose-the-positions-an-operator-changes), for [genetic algorithm elites](/guide/algorithms/genetic-algorithm#follow-one-generation) and [`TournamentSize`](/guide/fundamentals/operators#choose-compatible-operators) it is a share of the population, and for [`NumberOfOffspring`](/guide/algorithms/evolution-strategy#set-the-two-sizes) a ratio to `PopulationSize`.

:::

## Setting values outside the intended range

Every operator and algorithm setting has an intended range, which its documentation states. A value outside that range is not rejected just for being unusual. Each value falls into one of three tiers:

| Tier     | Values                                                                                          | Behavior                                                                                                                                                                                                      |
| -------- | ----------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Intended | The values the operator or algorithm was designed for, such as a mutation rate between 0 and 1. | Runs as documented.                                                                                                                                                                                           |
| Arguable | Values outside the intended range for which one behavior follows naturally.                     | Runs that behavior. A rate below zero or `NaN` never applies and a rate above one always does. Zero refinement iterations return the candidates unchanged.                                                    |
| Failure  | Values for which no behavior can be determined, because the operation would produce no result.  | [Rejected before the run starts](/guide/fundamentals/invariants-and-validation#settings). `RetryOperator` with fewer than one attempt and a `RepeatingEvaluator` with fewer than one repetition are examples. |

An experiment or a parameter schedule can therefore move a setting past its usual range without the run failing. A setting's remarks state its arguable values, and where its behavior differs from the literature.

## Configurations that hold delegates

By convention a configuration is data: it compares by value and can be serialized. A configuration you write may still hold a delegate or another live object, such as a callback into your host application. That has three consequences:

- The configuration can no longer be serialized, and neither can any graph that contains it.
- Its equality depends on the delegate. Two delegates are equal only when they have the same method and the same target. Two configurations holding the same delegate instance are equal, but two lambdas that capture separate state usually are not.
- The state the delegate captures is not part of the configuration. It belongs to you and survives across runs that reuse the configuration.

Library configurations that hold delegates run your code, such as `Observing` callbacks and `Trace` functions, so the same consequences apply to a graph that contains them.

## Change a configuration {#change-the-configuration}

Choose a tool by what you know about the target.

| What you know                                                              | What to use                                                        |
| -------------------------------------------------------------------------- | ------------------------------------------------------------------ |
| The property on the record you hold                                        | `with` or the parameter's `With`                                   |
| The path to a particular setting                                           | [`WithParameterValue`](#settings-by-path)                          |
| The object, type or condition that identifies the nodes to replace or wrap | `Substitute`                                                       |
| The changes should apply to a single run                                   | [The substitutions list of `CreateRun`](#substituting-for-one-run) |

### Rewrite a shared mutator

Replace one mutator everywhere it occurs and count the calls to Gaussian mutators. Does it matter which rule you apply first? Try the [interactive graph](#compare-the-rule-orders) or download the complete example into a [console project](/guide/getting-started#create-the-project).

<ExampleFile name="Program.cs">

::: details Imports for this example

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-rewrite-imports{csharp}

:::

Start with two genetic algorithms. The first uses Gaussian mutator `a` directly. The second uses a [pipeline](./operator-composition#sequential-composition) that applies `a` and then `b`. The two mutators have equal settings. Only `a` appears twice.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-shared-mutator{csharp}

Here `with` sets one property on the second algorithm. Changing `first.Mutator` in another copy would leave the pipeline pointing to the original `a`. Instead, apply two rules to the cycle.

1. **Select by reference.** `swap` replaces `a` with a `PolynomialMutator`. The replacement function runs once, and both slots receive the same object. The equal but distinct `b` stays in the graph.
2. **Select by predicate.** `count` finds Gaussian mutators and wraps them in `CountedOperator`. The predicate selects the concrete implementation. The replacement returns the broader mutation role so a wrapper can take its place.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-rewrite-rules{csharp}

### Compare the rule orders

<script setup>
import SubstitutionGraph from "../../.vitepress/theme/figures/SubstitutionGraph.vue";
</script>

<SubstitutionGraph>

Each choice starts from the original cycle. In each graph, the direct path from stage 1 meets the first branch of the pipeline. A wrapper has a child of its own, so a later rule can replace that child while keeping the wrapper.

</SubstitutionGraph>

The cycle, both stages and the pipeline are copied when their children change. Other branches, such as the evaluator, keep their original references. The stages still get separate execution scopes. [Sharing an executor](#sharing-executors) across stages is a separate choice.

### Run both versions

Use the same problem and seed for both versions. Each run owns a separate result for `calls`.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-rewrite-results{csharp}

</ExampleFile>

Run the program with `dotnet run`. The counter records one call per batch, even though each batch contains 19 candidates.

```text
Swap first: 3
Count first: 8
```

Why five extra calls? Each stage yields three states. Stage 1 creates its initial population and then mutates **two** batches. Stage 2 starts with the last population of stage 1, so it mutates **three** batches, passing each batch through both pipeline steps.

| Rule order    | Stage 1                     | Stage 2                                 | Total |
| ------------- | --------------------------- | --------------------------------------- | ----- |
| `swap, count` | No Gaussian remains here    | 3 calls to B                            | 3     |
| `count, swap` | 2 calls through A's wrapper | 3 through A's wrapper and 3 through B's | 8     |

Choose `swap, count` to measure the Gaussian operators remaining in the new design. Choose `count, swap` to keep measuring the original positions even after the implementation changes. Both searches use the same operators. The difference is what you measure.

## Substitution with `Substitute` {#rewriting-a-graph-with-substitute}

`Substitute` rewrites a configuration graph before it runs. It returns a new configuration with the selected configurations replaced and leaves the receiver unchanged.

**Check the replacement type.** `Substitute` returns the receiver’s static type. To wrap the root, use a compatible base or role such as `IOperator<Evaluation, RealVector>`. An incompatible replacement throws `InvalidOperationException`.

**Reuse the result.** Run it like a hand-built configuration. Equality and persistence depend on the nodes it contains.

### Select by reference

Name the configuration you placed and a function that returns its replacement. To keep the same implementation with different settings, use `with` inside the function.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-substitute-by-reference{csharp}

A reference selects exactly that configuration. Naming a configuration that is not in the graph, such as an equal but distinct copy, throws `InvalidOperationException`.

### Select by type or predicate

Type the parameter of the function to select every configuration of that type, and add a predicate to select by its properties. Selection by type or predicate reaches all matches in the graph, wherever they sit. A selection that matches nothing changes nothing and returns the receiver itself.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-substitute-by-type{csharp}

Give the lambda parameter its type, as above, instead of passing the type as an explicit type argument of `Substitute`: explicit type arguments bind to the receiver of the extension. `Substitution.Of<TConfiguration>(...)` takes them directly and creates a substitution you can pass to `Substitute`.

### Select by name

Use `.Named(name)` and [select by name](../execution/observability-and-analysis#select-by-name) to target equivalent boundaries across separately built graphs.

### What `Substitute` guarantees

Substitution follows declared child parameters. It cannot reach a configuration created later by a delegate during execution. Every replacement must fit its slot, or `Substitute` throws `InvalidOperationException`.

Rules run in order. Each visits matching nodes once, skips its own replacements and preserves sharing across matching slots. Slots for other operations retain the original or its child-updated copy.

| What an earlier rule did     | What a later rule sees                                                                                                                                                                                               |
| ---------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Wrapped the target           | The target remains inside the wrapper. A second wrapper for the same target goes inside the first. For example, `[observe, time]` gives `Observe(Time(evaluator))`, so timing finishes before the observer reads it. |
| Replaced the target outright | A reference to the removed object throws. A predicate looking for that object finds nothing.                                                                                                                         |
| Changed a child              | The parent still matches by its original identity, type and properties. The replacement function receives the copy with the updated child.                                                                           |
| Introduced a wrapper         | A type or predicate selection can match the new wrapper itself, including a `NamedOperator` wrapper.                                                                                                                 |

After substitution groups expand, duplicate occurrences of the same substitution instance apply once at the last position.

**Across separate calls**, each call starts from the graph you pass it. You can apply the same substitution again. Take references from the current graph, because changing a child also copies its ancestors.

**Persistence.** Save the resulting graph. Rules are transient. Delegate nodes cannot be persisted. Callback state belongs to the caller and survives across runs.

[Operator composition](/guide/fundamentals/operator-composition) and [Writing wrappers](/extend/writing-wrappers) show how authors write substitutions that wrap operators, and [Analysis of algorithm runs](/guide/execution/observability-and-analysis) shows the counters, clocks and analyzers that run through them.

## Substituting for one run

`CreateRun` applies its substitutions in one call and validates the result by default. Select targets from the configuration you pass in, including any budget or earlier rewrite. `run.Algorithm` exposes the rewritten graph. The original stays unchanged.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-substitute-for-one-run{csharp}

`evaluations` identifies a counter. `run.Result(evaluations)` retrieves this run’s `CountAccumulator`. Use `Substitute` directly to keep the instrumented configuration.

## Sharing executors

A scope resolves one executor per configuration and problem reference pair. Different problem objects get separate executors. Child scopes such as cycle turns normally start fresh, resetting private state such as termination counts.

Place `Sharing` on the algorithm enclosing all uses. The nearest sharing scope owns the executor for that reference. Descendants reuse its state and resolved children. To reuse a child independently, share it too. Equal but distinct nodes and separate runs stay independent.

The example runs three turns of an inner algorithm that stops after three iterations. Without `Sharing`, every turn counts its own three iterations. Sharing the terminator carries its count across the turns, so the later turns stop after a single iteration each.

<CycleSharing>

Each dot represents one iteration. With a fresh terminator, the cycle runs 3 + 3 + 3 iterations. With one shared terminator, it runs 3 + 1 + 1. Each later turn yields once before checking the limit.

</CycleSharing>

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-sharing{csharp}

**Counters and durations** normally accumulate at the run root across turns. Sharing one creates a local accumulator, which budgets use to reset counts each turn. `run.Result(counter)` and its clocks still read the root accumulator, so totals can differ.

Share only what should persist. Sharing a cached evaluator of a cycle, for example, keeps the cache across turns while terminators and budgets restart. `Sharing` does not synchronize concurrent use.

`Substitute` redirects sharing to a replacement or changed copy. Wrapping retains the shared inner node. `Substitute` throws if the target appears only in a `Sharing` entry and in no slot. See [scope rules](/contributing/architecture/execution-resolution#shared-configurations) for details.

## Next steps

- [Operator composition](/guide/fundamentals/operator-composition) continues the guide with configurations that combine operators.
- [Algorithm runs](/guide/execution/running-algorithms) and [Experiments](/guide/execution/experiments) use configurations in runs and in comparisons.
- [Operator composition](/guide/fundamentals/operator-composition) and [Writing wrappers](/extend/writing-wrappers) show how to author configurations that wrap and compose others.
- The [glossary](/reference/glossary) defines configuration, configuration graph, parameter, substitution and shared configuration.
