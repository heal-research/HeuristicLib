# Inspecting configurations

Ask the catalog what an entry needs before you choose it. A description lists the settings and children of one configuration, shows their defaults and binds its type arguments to the slot it would fill.

The examples build a genetic algorithm for `IAlgorithm<RealVector>` that mutates one position with Gaussian noise of strength 0.1, for the four-dimensional Sphere problem.

::: details Namespaces for the examples
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#imports{csharp}
:::

## Describe an entry for a slot

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#describe-algorithm{csharp}

`Describe` returns the open description of `GeneticAlgorithm<>`. `Bind<IAlgorithm<RealVector>>()` infers the candidate type from the slot. In the bound description, `IsBound` is true, `ConfigurationType` is `GeneticAlgorithm<RealVector>` and `TypeArguments` holds `RealVector`. `Parameters` maps each document key to a `ParameterDescription`.

`IsBound` only says that every type argument is known. Required settings can still be missing, and whether the algorithm supports a run still depends on the problem and the children you select.

## Read the inputs

The bound genetic algorithm has 14 inputs. These are the ones the example sets or relies on:

| Key                  | Participation | Required | Accepts null | Value         |
| -------------------- | ------------- | -------- | ------------ | ------------- |
| `Creator`            | child         | yes      | no           | configuration |
| `Crossover`          | child         | yes      | no           | configuration |
| `Mutator`            | child         | yes      | no           | configuration |
| `PopulationSize`     | setting       | no       | no           | integer       |
| `MaximumGenerations` | setting       | no       | yes          | integer       |
| `MutationRate`       | setting       | no       | no           | real          |
| `Selector`           | child         | no       | no           | configuration |
| `Terminator`         | child         | no       | yes          | configuration |

The others are `Evaluator`, `Reevaluation`, `Refiner`, `Elites`, `NumberOfOffspring` and the inherited `Interceptor`.

- `Participation` says whether an input is a setting, a child configuration or a reference to a configuration that the graph defines elsewhere.
- `IsRequired` means that a document must supply the key. `IsNullable` says whether it accepts an explicit null. A required input can still accept null.
- `ValueType` is the declared type, such as `IOperator<Mutation, RealVector>` for `Mutator`.
- `Shape` is the structure of the accepted value, which the last column shows. It follows the conversions of the catalog, so a setting type without a converter has the shape `Unknown`.
- `HasKnownDefault` says whether `DefaultValue` holds the value that an omitted input takes. Here `PopulationSize` defaults to 100, `MutationRate` to 0.1 and `Selector` to a `TournamentSelector` of size 2. The unbound description knows none of them, because reading them needs an instance.

The catalog reads such defaults from an instance that it constructs with placeholders for the required inputs. A constructor that rejects the placeholders leaves them unknown, and a property that fails on them leaves its own default unknown. The default of a constructor argument needs no instance. `CountedOperator` declares its `metric` argument with a default, so its `Metric` input reports `Invocations` even before binding.

The Gaussian mutator for the `Mutator` slot has three inputs:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#describe-mutator{csharp}

| Key                          | Participation | Required | Accepts null | Value                                    |
| ---------------------------- | ------------- | -------- | ------------ | ---------------------------------------- |
| `Positions`                  | setting       | yes      | no           | `Count` as integer or `Fraction` as real |
| `MutationStrength`           | setting       | yes      | no           | real                                     |
| `MutationStrengthAdaptation` | child         | no       | yes          | configuration                            |

`Positions` and `MutationStrength` are constructor arguments without defaults, so they are required. `Positions` is a `CountOrFraction`. The integer `1` changes exactly one position, while the real `1.0` changes every position.

## Read the help texts

`Description` explains the entry, and each input has a `Description` of its own. The mutation rate of the genetic algorithm reads:

> The probability that an offspring is mutated. The expected value is in `[0, 1]`.

The text is plain, with code in backticks. A name of another input is its document key, so an editor can link `` `PopulationSize` `` in the text of `Elites` to that field. `Description` is null when the component's assembly declares no text. [Configuration document format](/reference/configuration-format#help-texts) lists what the backticks can hold, and [Authoring discoverable configurations](/extend/configuration#explain-the-component-and-its-inputs) shows where the texts come from.

## Bind a child to its slot

Bind a candidate child to the `ValueType` of the slot it would fill. A pipeline mutator for the mutation slot needs a list of real-vector mutators:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#describe-list{csharp}

The result describes `PipelineOperator<Mutation, RealVector>`. `ChildOperators` has `IsList` set, and its `ValueType` describes one element, the same `IOperator<Mutation, RealVector>` as the slot. Use the key `ChildOperators` in documents.

`Bind` throws when the configuration does not fit the slot, fits it in more than one way or violates a constraint. A binding keeps what earlier bindings inferred. An argument that one slot leaves open can be refined by a later, more specific slot.

## Choose a type by name

Some inputs select a type argument by name instead of holding a value. A `CountedAlgorithm` bound to `IAlgorithm<RealVector, PopulationState<RealVector>>` is still unbound, because the slot does not say what to count. Its required `Observation` input lists `Calls` and `Iterations` in `Choices`, and a document supplies one of those names as text.

## Describe an entry to a client

`ToJson()` writes a description without CLR types, for an editor or a client in another language. The JSON has its own format version, currently `1`:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/CatalogGuideSpecs.cs#describe-json{csharp}

The writer emits compact JSON. Indented for reading, the entry for `Positions` is:

```json
{
  "key": "Positions",
  "description": "The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a per-position probability, expected in `[0, 1]`, and `1.0` means all positions.",
  "required": true,
  "nullable": false,
  "participation": "setting",
  "shape": {
    "kind": "choice",
    "alternatives": {
      "Count": {
        "kind": "integer"
      },
      "Fraction": {
        "kind": "real"
      }
    }
  }
}
```

- `description` is the [help text](#read-the-help-texts). It is absent when there is none.
- `participation` is `setting`, `child` or `reference`.
- `shape.kind` describes the value: `boolean`, `integer`, `real`, `decimal`, `text`, `enumeration` with its `choices`, `choice` with named `alternatives`, `sequence` with an `element`, `object` with `fields`, or `configuration`. A list of children or references is a `sequence` of `configuration`.
- A `configuration` shape does not name the contract its slot requires. The host answers that with a [compatibility query](./compatibility).
- `runtime` marks a value that only the host can supply, such as a callback or a cancellation token. `unknown` means that the catalog has no conversion for the setting type.
- An absent `defaultValue` means that the default is unknown or that a document of this catalog cannot hold it, such as a default child that the catalog does not expose or a value that its converter rejects. A known null default appears as JSON null. Defaults use the value encoding of [configuration documents](/reference/configuration-format).

[Integrating external applications](/guide/interop/configuration) shows how a client reads these descriptions.

## Next step

[Find compatible components](./compatibility) to list the catalog entries that fit the mutation slot.
