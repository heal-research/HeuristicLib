# Configurations

Use one algorithm as the starting point for several experiments. You can change a setting, replace an operator wherever it occurs, or attach a counter to a single run.

An algorithm and its operators are immutable **configurations**. A run builds [executors](/guide/#configurations-and-executors) from them. If you already have a working algorithm, jump to [changing a configuration](#change-the-configuration) or [sharing executors](#sharing-executors).

## The configuration graph

A configuration holds child configurations. A genetic algorithm holds its creator, crossover, mutator, selector and evaluator. A cycle holds the algorithms it repeats. Together they form the **configuration graph** below the algorithm you pass to a run.

Identity in the graph is the object reference. Two `GaussianMutator` configurations with equal settings are equal by value, but they are different nodes: the graph holds the one you placed, and only that one. Not every configuration has value equality. A `Counter` or a `Duration` stands for one count or time of a run and compares by reference, so two counters are different counters even when you create them alike.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-graph{csharp}

Every configuration declares its settings and children as **parameters**. A parameter reports the child configurations it holds for a given owner with `GetChildren`. The graph consists of what the declared parameters reach, so a configuration that declares no parameters is a leaf. [Why the configuration declares its properties](/extend/writing-algorithms#why-the-configuration-declares-its-properties) explains how authors declare them.

## Declared parameters

Each configuration type exposes its parameters as typed values, such as `GeneticAlgorithm<RealVector>.PopulationSizeParameter`. A parameter reads the current value with `Get` and creates a copy of the configuration with a replacement through `With`. The original stays unchanged. Code that knows only a parameter, not the configuration type, can read and change a setting this way.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-parameters{csharp}

`GetParameters()` lists every declared parameter of a configuration. Each reports its `Name` and `ValueType` and returns its value for an owner with `GetValue`. Experiments use the same declared parameters when they vary a setting across runs ([Experiments](/guide/execution/experiments)).

## Settings by path {#settings-by-path}

C# code reads properties and changes a configuration with `with`. Experiments, Python and user interfaces receive setting names as data instead, and address a setting by its parameter path. A path names parameters from the root configuration, separated by dots, such as `Mutator.MutationStrength`; an index selects one configuration of a list, as in `Algorithms[1].PopulationSize`.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-parameter-paths{csharp}

C# code that varies a nested setting in an experiment can compose the same path from descriptors instead. `Then` continues from the configuration a slot holds to one of its parameters, and `At` selects a list entry:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-composed-parameter-paths{csharp}

A composed path has the same `Text` as its string and yields the same labels. The compiler checks that each configuration fits the slot that holds it, and `WithParameterValue` takes only values of the declared type. `VaryBy` checks the values of a path when it is called. Whether each slot holds a configuration that declares the next descriptor, here a `GaussianMutator`, is checked when the path is applied.

Continue with a name instead of a descriptor when any configuration with a parameter of that name will do. Several mutators declare their own `Positions`, and this path fits each of them:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-parameter-path-names{csharp}

### Choose a path form

| Form           | What it checks                                                                                                   |
| -------------- | ---------------------------------------------------------------------------------------------------------------- |
| Descriptor     | `descriptor.With(configuration, value)` checks the value type at compile time.                                   |
| Composed path  | Typed segments preserve the declared value type. Applying the path checks the actual configuration in each slot. |
| Name or string | `ParameterPath.Parse` creates an untyped path. Applying it checks names and values at runtime.                   |

`VaryBy` accepts all three forms. Read and write a parsed path with `GetValue` and `WithValue`. A missing name throws `ArgumentException` and lists the parameters available at that point.

### Inspect shared settings

`GetParameterValues()` returns the path, descriptor and value of each reachable parameter. A shared configuration appears under the first path that reaches it. `WithParameterValue` updates **every reference** to that configuration in the returned graph, just like a [substitution](#rewriting-a-graph-with-substitute).

::: details Numeric values from JSON or Python

A numeric conversion succeeds when converting back gives the original number.

| Destination | Accepted examples    | Rejected example                        |
| ----------- | -------------------- | --------------------------------------- |
| `int`       | `20L`, `20.0`, `20m` | `20.5`                                  |
| `float`     | The double `0.5`     | The double `0.1`, which loses precision |

A `double` accepts `1` or `0.5m`. Only `float` and `double` accept NaN and infinity. A `CountOrFraction` interprets an integer as a count and a real number as a fraction. [Compare `1` with `1.0`](/guide/fundamentals/operators#choose-the-positions-an-operator-changes).

:::

## Setting values outside the intended range

Every operator and algorithm setting has an intended range, which its documentation states. A value outside that range is not rejected just for being unusual. Each value falls into one of three tiers:

| Tier     | Values                                                                                          | Behavior                                                                                                                                                                                              |
| -------- | ----------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Intended | The values the operator or algorithm was designed for, such as a mutation rate between 0 and 1. | Runs as documented.                                                                                                                                                                                   |
| Arguable | Values outside the intended range for which one behavior follows naturally.                     | Runs that behavior. A rate below zero or `NaN` never applies and a rate above one always does. Zero refinement iterations return the candidates unchanged.                                            |
| Failure  | Values for which no behavior can be determined, because the operation would produce no result.  | [Rejected before the run starts](/guide/fundamentals/invariants-and-validation#settings). `Retry` with fewer than one attempt and a `RepeatingEvaluator` with fewer than one repetition are examples. |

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
2. **Select by predicate.** `count` finds Gaussian mutators and wraps them in `Counted`. The predicate selects the concrete implementation. The replacement returns the broader mutation role so a wrapper can take its place.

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

Run the program with `dotnet run`. The counter records one call per batch, even though each batch contains 20 candidates.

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

**Check the replacement type.** The result has the receiver's static type, so a replacement of the receiver itself must be assignable to that type. The role interface, such as `IOperator<Evaluation, RealVector>`, is the usual type for a receiver that a wrapper replaces, and a compatible base type also works. A wrapper does not fit a receiver typed by a concrete configuration it does not derive from, and `Substitute` throws `InvalidOperationException`.

**Reuse the result.** The result is an ordinary configuration, equal by value to the same graph written by hand, as far as its nodes have value equality. It is the configuration that runs, so run it like any other. Whether you can compare or store it depends on what the graph contains: a `Counter` compares by reference, and a node that holds a delegate cannot be persisted.

### Select by reference

Name the configuration you placed and a function that returns its replacement. To keep the same implementation with different settings, use `with` inside the function.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-substitute-by-reference{csharp}

A reference selects exactly that configuration. Naming a configuration that is not in the graph, such as an equal but distinct copy, throws `InvalidOperationException`.

### Select by type or predicate

Type the parameter of the function to select every configuration of that type, and add a predicate to select by its properties. Selection by type or predicate reaches all matches in the graph, wherever they sit. A selection that matches nothing changes nothing and returns the receiver itself.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-substitute-by-type{csharp}

Give the lambda parameter its type, as above, instead of passing the type as an explicit type argument of `Substitute`: explicit type arguments bind to the receiver of the extension. `Substitution.Of<TConfiguration>(...)` takes them directly and creates a substitution you can pass to `Substitute`.

### Select by name

When you cannot hold a reference to the target, for example because a factory method built the configuration, wrap the target with `.Named(name)` when you build it and select the name with a predicate. A name selects the same logical boundary in configurations that were built separately. [Select by name](/guide/execution/observability-and-analysis#select-by-name) shows the predicate and the rules for names.

### What `Substitute` guarantees

Substitution follows declared child parameters. It cannot reach a configuration created later by a delegate during execution. Every replacement must fit its slot, or `Substitute` throws `InvalidOperationException`.

**Within a single call**, rules apply in the order you supply them. A rule visits each matching node once and skips its own replacement. If several slots point to one matching node, they receive one shared replacement. A slot for a different operation keeps the original node, or its updated copy if a child changed.

| What an earlier rule did     | What a later rule sees                                                                                                                                                                                               |
| ---------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Wrapped the target           | The target remains inside the wrapper. A second wrapper for the same target goes inside the first. For example, `[observe, time]` gives `Observe(Time(evaluator))`, so timing finishes before the observer reads it. |
| Replaced the target outright | A reference to the removed object throws. A predicate looking for that object finds nothing.                                                                                                                         |
| Changed a child              | The parent still matches by its original identity, type and properties. The replacement function receives the copy with the updated child.                                                                           |
| Introduced a wrapper         | A type or predicate selection can match the new wrapper itself, including a `Named` wrapper.                                                                                                                         |

After substitution groups expand, duplicate occurrences of the same substitution instance apply once at the last position.

**Across separate calls**, each call starts from the graph you pass it. You can apply the same substitution again. Take references from the current graph, because changing a child also copies its ancestors.

**For persistence**, keep the resulting configuration. It contains the nodes the rules placed. The rules themselves are never stored. A node holding a delegate, such as a `Trace` function or an `Observing` callback, cannot be persisted. State captured by a callback belongs to the caller and survives reuse across runs.

[Operator composition](/guide/fundamentals/operator-composition) and [Writing wrappers](/extend/writing-wrappers) show how authors write substitutions that wrap operators, and [Analysis of algorithm runs](/guide/execution/observability-and-analysis) shows the counters, clocks and analyzers that run through them.

## Substituting for one run

`CreateRun` accepts a list of substitutions. It applies them to the algorithm in one `Substitute` call, so the rules above hold for the list, and it validates the result by default ([Validation and invariants](/guide/fundamentals/invariants-and-validation#when-validation-happens)). Name the targets of the list from the configuration you pass to `CreateRun`: when a budget or an earlier `Substitute` call produced it, take them from that result, not from the algorithm it was made from. The run uses the substituted configuration, exposed as `run.Algorithm`. The algorithm you passed is unchanged, so the substitutions apply to that run only.

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-substitute-for-one-run{csharp}

`evaluations` is a `Counter` configuration: it holds no count. The run creates a `CountAccumulator` for it and owns that accumulator as a run result, which is why the example reads the count from `run.Result(evaluations)`. Use `Substitute` directly when the instrumented configuration should be kept, and the list of `CreateRun` when it should not. [Algorithm runs](/guide/execution/running-algorithms) covers creating, streaming and completing runs.

## Sharing executors

A run resolves configurations to executors within a scope. Within one scope an executor is bound per configuration reference and problem reference: asking again for the same configuration and problem returns the same executor, and a different problem object gets an executor of its own. A child scope, such as one turn of a cycle or one stage of a pipeline, builds its own executors instead of reusing those of the scope above. Without `Sharing`, every turn therefore starts with fresh private state, such as the iteration count of a terminator.

`Sharing` marks configurations that the child scopes below it use through one executor. Place it on the algorithm that encloses every use and name the configurations by reference. The nearest scope that shares a configuration owns its executor, and every request for it from that scope and from the scopes below receives that executor. Equal but distinct configurations keep separate executors. A shared executor keeps its private state and its resolved children across those scopes, and each run builds new ones. Its own children stay its own unless you share them too.

The example runs three turns of an inner algorithm that stops after three iterations. Without `Sharing`, every turn counts its own three iterations. Sharing the terminator carries its count across the turns, so the later turns stop after a single iteration each.

<CycleSharing>

Each dot represents one iteration. With a fresh terminator, the cycle runs 3 + 3 + 3 iterations. With one shared terminator, it runs 3 + 1 + 1. Each later turn yields once before checking the limit.

</CycleSharing>

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ConfigurationDocumentationSpecs.cs#configuration-sharing{csharp}

Counters and durations follow the same rule with one difference. The accumulators they resolve to are run results, so without `Sharing` a `Counter` or `Duration` normally resolves to one root accumulator for the whole run, whichever scope asks, and the count adds up across turns. Sharing it gives the sharing scope an accumulator of its own. A budget does this to restart its count each time it is built, as in every turn of a cycle. `run.Result(counter)` and clocks built from the counter still read the root's accumulator, which can differ from the one the sharing scope counts into. [Analysis of algorithm runs](/guide/execution/observability-and-analysis#count-time-and-observe-an-operator) shows counters and durations in use.

Share only what should persist. Sharing a cached evaluator of a cycle, for example, keeps the cache across turns while terminators and budgets restart. `Sharing` does not synchronize concurrent use.

`Substitute` keeps a `Sharing` entry pointing at the configuration it shares. When a substitution replaces a shared configuration outright, the entry names the replacement. When it wraps the shared configuration, for example with a counter, the entry keeps naming the inner configuration, which the wrapper still contains. When a substitution changes a child of the shared configuration, the entry names the changed copy. Naming a configuration that appears only in a `Sharing` entry, and in no slot, throws. [Writing meta-algorithms](/extend/writing-meta-algorithms) and [execution resolution](/contributing/architecture/execution-resolution#shared-configurations) describe the scope rules and the author's responsibilities.

## Next steps

- [Operator composition](/guide/fundamentals/operator-composition) continues the guide with configurations that combine operators.
- [Algorithm runs](/guide/execution/running-algorithms) and [Experiments](/guide/execution/experiments) use configurations in runs and in comparisons.
- [Operator composition](/guide/fundamentals/operator-composition) and [Writing wrappers](/extend/writing-wrappers) show how to author configurations that wrap and compose others.
- The [glossary](/reference/glossary) defines configuration, configuration graph, parameter, substitution and shared configuration.
