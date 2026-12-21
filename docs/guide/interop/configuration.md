# Configuration documents

Use `HEAL.HeuristicLib.Configuration` in the core package to edit a draft, exchange it as JSON or construct a configuration graph. The document format is experimental. Keep the library version alongside saved documents while compatibility rules are evolving.

## Edit a draft

A document can be opened before a host knows the type or has all required settings. Collection expressions construct immutable maps. To set a missing leaf, supply its parent first.

```csharp
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems.TestFunctions;

var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
[
    ("PopulationSize", 100),
    ("Mutator", new ConfigurationValue.Reference("mutation"))
]),
[
    ("mutation", new ConfigurationDefinition("RealVector.GaussianMutator",
    [
        ("MutationStrength", 0.1)
    ]))
]);

var updated = draft.WithParameterValue("Mutator.Positions", 1.0)
    .WithParameterValue("MaximumGenerations", ConfigurationValue.Null);

var json = ConfigurationJson.Write(updated);
var opened = ConfigurationJson.Read(json);
opened.ValidateReferences().ThrowIfInvalid();
```

- `WithoutParameterValue` removes a supplied value. Explicit null and omission remain distinct.
- A path follows intermediate references. Editing `Mutator.Positions` updates the shared definition. Replacing `Mutator` rewires just that slot. Reading the final slot returns its stored link.
- Equal inline definitions remain independent. Explicit executor sharing stays in the algorithm's `Shared` setting.
- `ValidateReferences` checks missing links and cycles in all definitions. Parsing preserves broken links for repair. Reference validation alone cannot establish that an algorithm is executable.
- Maps compare by entries regardless of insertion order. Sequences preserve order. Definition identifiers participate in document equality.

## Experimental JSON conventions

The envelope contains a positive integer `version`, a `root` definition and optional named `definitions`. A definition has a `type` and optional `parameters`. A link uses `{"$ref":"mutation"}`. The writer sorts keys ordinally and escapes structured data containing reserved fields with `$data`. Unknown configuration types and settings survive editing. Extra envelope fields and duplicate keys are errors. The writer rejects unpaired UTF-16 surrogates in text and keys to preserve them losslessly.

Integers within JavaScript's safe range and finite nonintegral doubles use JSON numbers. The writer tags integral doubles (including negative zero) and nonfinite doubles with `$real`, larger integers with `$integer` and decimals with `$decimal`. For example, `1` and `{"$real":"1"}` preserve the count and fraction alternatives even after a JavaScript client rewrites the JSON. These tags are experimental. The editor preserves positive version numbers when the document uses the current JSON structure. A newer format that adds envelope or definition fields can still fail to parse. HLib does not migrate documents. Only version `1` can currently be built.

### Scalar settings

The document stores a value independently of the setting that will receive it. For example, an editor can save `256` in a draft. If the setting is a `byte`, `CheckBuild` reports the out-of-range value at that setting's path. The portable `integer` shape alone does not specify the range.

- **Integers.** Use integer values for signed and unsigned 8-, 16-, 32-, 64- and 128-bit settings and for `BigInteger`. For example, send `ulong.MaxValue` as `{"$integer":"18446744073709551615"}` to preserve it in JavaScript.
- **Floating point.** A real value such as `0.1` rounds to the precision of `Half`, `float` or `double`. An integer input must be exactly representable. HLib rejects a finite number that overflows to infinity or a nonzero number that rounds all the way to zero. Send `{"$real":"-0"}` to preserve negative zero and use the same tag for `NaN`, `Infinity` and `-Infinity`.
- **Decimal.** Supply an integer in range or a tagged decimal such as `{"$decimal":"0.125"}`. A plain JSON fraction becomes a binary floating-point value and cannot initialize a decimal setting.
- **Characters.** Supply a string containing one UTF-16 code unit outside the surrogate range, such as `"ä"`. Use a string setting for text that needs more than one code unit.

## Discover and construct

Only public configuration types that declare their own `[Configuration("id")]` participate. A derived configuration needs its own identifier. Import `HEAL.HeuristicLib.Configuration.Declarations` for `[Configuration]`, `[ConfigurationOption]`, `[ConfigurationChoice]` and `[ConfigurationArgument]`. That namespace holds only these declarations, so a configuration can opt in without depending on documents or catalogs. A host selects the assemblies to scan and can restrict the resulting catalog with `Where`. Discovery passes identifiers and types to the catalog. Construction never looks up an assembly or CLR type name supplied by the document.

Call `catalog.Validate()` after filtering to check declarations. Each diagnostic identifies an entry by its catalog identifier. Duplicate identifiers still fail discovery because the catalog cannot distinguish them. An open declaration may need additional checks after binding.

Complete the draft and bind the algorithm to a real-vector candidate type.

```csharp
var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
var complete = opened
    .WithParameterValue("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator"))
    .WithParameterValue("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover"))
    .WithParameterValue("MaximumGenerations", 8);

var report = catalog.CheckBuild<GeneticAlgorithm<RealVector>>(complete);
report.ThrowIfInvalid();
var algorithm = catalog.Build<GeneticAlgorithm<RealVector>>(complete);
var saved = ConfigurationJson.Write(catalog.Export(algorithm));
var reloaded = catalog.Build<IAlgorithm<RealVector>>(ConfigurationJson.Read(saved));
```

Use `CheckBuild<T>` to display diagnostics before construction. It checks the version and references first, then checks reachable declarations, inputs and bindings. It uses the host's converters, so use trusted implementations. It does not run instance constructors or instance property initializers. Reading static parameter declarations can run type initializers. A constructor can still reject the values, and an initializer can supply a child that the host excluded. Call `Build<T>` directly when you only need the constructed graph.

Construction infers type arguments from the requested slot and the supplied children. For example, a consumer wrapper accepting an `IAlgorithm<TCandidate, TSearchState>` child can infer its search state from that child when the root slot specifies only the candidate. A shared definition can get its type arguments from a typed use elsewhere in the graph, even if a reference list comes first. Diagnostics use `root.Mutator` for a slot and `definitions[id]` for a named definition. It checks declared parameters, required properties and public constructors. Omitted optional settings take their C# defaults. Export writes the effective settings and assigns local identifiers to repeated references. The example uses explicit operators because the problem may have no recommendations. Execution compatibility still depends on the problem and the normal run validation.

### Select the root type at runtime

A host can choose a closed configuration class or interface from its own allowed types and pass it directly. Keep the choice in the host so clients only need catalog identifiers.

```csharp
Type rootType = typeof(IAlgorithm<RealVector>);
var candidates = catalog.FindCompatible(complete, "Mutator", rootType);
catalog.CheckBuild(complete, rootType).ThrowIfInvalid();
IConfigurationNode root = catalog.Build(complete, rootType);
```

## Inspect a configuration before constructing it

Use the same catalog to inspect the available inputs and bind a configuration to the type of a slot. For example, an editor can ask which settings a pipeline mutator would need in a real-vector genetic algorithm.

```csharp
var open = catalog.Describe("GeneticAlgorithm");
var ga = open.Bind<IAlgorithm<RealVector>>();
var slot = ga.Parameters["Mutator"];
var pipeline = catalog.Describe("PipelineMutator").Bind(slot.ValueType);
var children = pipeline.Parameters["ChildOperators"];
```

The constructor's `childOperators` argument initializes the inherited `ChildOperators`. Use the document key `ChildOperators` when editing the document. When `IsList` is true, `ValueType` describes one element. `ConstructorArgument` identifies the argument and its full input type.

- `IsRequired` means the document must supply the key. `IsNullable` tells you whether explicit null is accepted.
- Check `HasKnownDefault` before using `DefaultValue`. A constructor can specify a known null default. An optional property such as `PopulationSize` receives its initializer during construction, so its default is unknown to the description.
- `Bind` returns a description with the inferred `TypeArguments`. An unbound argument remains a generic parameter. For example, binding `CountedAlgorithm` to an algorithm slot can leave the observation type unresolved. Its required `Observation` input offers `Calls` and `Iterations` through `Choices`.
- `IsBound` only describes generic binding. Settings may still be missing, and execution support still depends on the problem and the configured children.

Open generic types cannot expose the values of their static parameter lists. Descriptions infer their inputs from public static typed members named `<Name>Parameter` beside each `Parameters` list, including inherited lists. Use that convention when writing generic configurations. Once bound, the static lists supply the actual `IParameter` objects. A semantic input such as `Observation` selects a type argument and has no corresponding instance parameter.

### Let a document choose a type argument

Use `[ConfigurationChoice]` on a generic parameter when no declared input determines it. For example, a consumer can offer two ways to scale an offset. With the parameter generator enabled, the declaration looks like this.

```csharp
public interface IScaling { static abstract double Apply(double value); }

[ConfigurationOption("Identity")]
public readonly struct IdentityScaling : IScaling
{
    public static double Apply(double value) => value;
}

[ConfigurationOption("Doubled")]
public readonly struct DoubledScaling : IScaling
{
    public static double Apply(double value) => 2 * value;
}

[Configuration("Consumer.ScaledOffset")]
public sealed partial record ScaledOffset<[ConfigurationChoice("Scaling")] TScaling>
    : IConfigurationNode<IAdaptation> where TScaling : IScaling
{
    public ScaledOffset(double offset) => Offset = offset;

    [Parameter] public double Offset { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope) =>
        new AdaptedOffset { Offset = TScaling.Apply(Offset) };
}
```

Set `"Scaling": "Doubled"` alongside `"Offset": 1.5` to build `ScaledOffset<DoubledScaling>`. The catalog discovers public options in the selected assemblies and uses their types as generic arguments without constructing them. Export writes the option name. Keep the choice key distinct from other inputs and option names unique within each choice.

The catalog closes a generic option once the other inputs supply the types its constraints need. For example, `CountedAlgorithm` uses the candidate and search state to close the selected observation type. The constraints must determine the option's type arguments unambiguously, and the result must agree with any binding the slot already supplies.

Inspect `catalog.Options` to see the available types and names. Use `catalog.WhereOption((name, type) => name != "Doubled")` to exclude that name from descriptions, construction and export. Filtering configurations with `Where` keeps the options. Run `Validate()` after filtering to catch choices with no remaining option.

### Generic matching limits

When both the candidate and the slot have fully specified types, the catalog uses CLR assignability. For example, an `IConfigurationNode<AdaptedScale>` fits an `IConfigurationNode<IAdaptation>` slot because the node's type parameter is covariant and `AdaptedScale` implements `IAdaptation`. This applies whether the document stores the child inline or by reference.

For open types, inference matches type arguments exactly. It does not search for a common base type through variance or infer an argument from an array element type such as `T[]`. A candidate query can leave constraints such as `class`, `struct`, `new()` or constraints involving another type parameter unresolved. Check the completed draft with `CheckBuild` before construction.

## Find candidates for a child slot

Before creating a draft, call `catalog.FindCompatible(typeof(IAlgorithm<RealVector>), execution)` to choose a root algorithm. Pass a closed configuration class or interface. You can omit the execution signature when the problem is still unknown.

Query the catalog when a user opens a child selector. An incomplete draft is sufficient. The following example asks about the genetic algorithm's mutation slot before any children have been selected.

```csharp
var empty = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
var execution = ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();
var matches = catalog.FindCompatible<IAlgorithm<RealVector>>(empty, "Mutator", execution);
var choices = matches.Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
    .Select(match => match.ToPortable()).ToArray();
```

If you already have the slot description, call `catalog.FindCompatible(ga.Parameters["Mutator"], execution)`. All three queries return describable entries ordered by identifier. Use `catalog.Validate()` to see why an entry was skipped. Multiple possible contracts remain conditional until the slot is refined. Each match includes the candidate description with any bindings inferred from the slot. The portable result contains the identifier, decision and reason.

- **Compatible** means the declared slot and known execution requirements fit. For example, a Gaussian mutator fits this bounded real-vector execution.
- **Conditional** means a decision depends on unresolved type arguments, missing execution information, selected children or an instance's own support check. A pipeline can require further checks for each mutator it contains.
- **Incompatible** means a declared requirement fails. A selector cannot fill a mutation slot. A Gaussian mutator requires more than a general real-vector search space.

Paths can cross references and list entries, such as `Mutator.ChildOperators[0]`. The owners along the path must exist. The target can be absent. For a reference list, offer existing nodes from the graph. Use candidate discovery for child slots only.

When the target already has a child, `FindCompatible` asks what could replace it. The query ignores that child's contribution to type inference. Siblings, other list entries and other uses of a shared definition still constrain the result. For example, replacing the only algorithm in a cycle can leave its search state open and yield a **Conditional** match. If another algorithm remains in the cycle, it can determine the required search state. The query leaves the draft unchanged.

Supply the execution **at the slot** when known. A parent can map its children to a different execution. Discovery never constructs the parent to evaluate its mappings. Omit the execution if the mapping is unknown.

A consumer-defined operator that inherits `Supports` from an HLib base can use the same static execution checks as that base. If your type implements or overrides `Supports` itself, discovery leaves execution support **Conditional** even when you supply an execution signature. Check the configured instance before running it.

## Check a configured graph

```csharp
var problem = new TestFunctionProblem(new SphereFunction(4));
var persistence = catalog.CheckExport(algorithm);
var support = SearchConfigurationValidation.Validate(algorithm, execution);
var validation = SearchConfigurationValidation.Validate<RealVector>(algorithm, problem, execution);
```

Each result is a `ValidationReport`. Export checks the actual values and catalog visibility, including runtime dependencies. The signature check follows execution mappings and checks the selected children. Full validation also checks settings and problem requirements. An algorithm with a population size of zero can be saved and reopened for repair even though it fails full validation. For an incomplete document, use `ValidateReferences()` and save the draft directly.

## Send a description to a client

A Python client or browser can inspect a description without loading HLib. Export the open description or bind it first to include what the host knows about the slot.

```csharp
var description = catalog.Describe("GeneticAlgorithm").ToPortable();
var json = description.ToJson();
```

The description has its own format version, currently `1`. Its `id`, `isBound` and `parameters` describe one catalog entry. For example, a client can read the mutation slot from the JSON.

```python
import json

description = json.loads(payload)
mutator = next(p for p in description["parameters"] if p["key"] == "Mutator")
assert mutator["required"] and mutator["participation"] == "child"
assert mutator["shape"] == {"kind": "configuration"}
```

- `participation` distinguishes a setting, a child and a reference. Both a pipeline's children and a sharing wrapper's references have sequence shapes.
- `shape.kind` describes the value. An enumeration lists `choices`. A choice maps named `alternatives` to shapes. For example, Gaussian mutation accepts an integer count or a real fraction for `Positions`. The names describe the alternatives. Supply the numeric value in the document.
- A configuration shape does not name the contract its slot requires. To offer candidates, the host queries the slot and sends the portable matches, as [Find candidates for a child slot](#find-candidates-for-a-child-slot) shows.
- An absent `defaultValue` means the portable default is unknown. A known null default appears as JSON null. Defaults use the same value encoding as configuration documents.
- `runtime` identifies a host dependency such as a callback. `unknown` means the current binding and catalog cannot describe the value.

### Add a setting type

Implement `IConfigurationValueConverter<T>` for a setting. Return the portable shape from `Describe`, write a document value in `Encode`, and validate that representation in `Decode`. For a sequence shape, the catalog checks items before decoding and reports mismatches at paths such as `Target[0]`. The converter still checks requirements such as the number of coordinates. Shape checks preserve the original value kind. A JavaScript client can write `2.0` as `2`, so a converter for real coordinates should handle both `ConfigurationValue.Real` and exactly representable `ConfigurationValue.Integer` values.

Mark a public, concrete, nongeneric converter class with `[ConfigurationConverter]` and give it a public parameterless constructor. `Discover` creates converters from trusted assemblies before filtering. An invalid declaration or duplicate conversion fails discovery. Include the HLib assembly to discover `RealVectorConverter` and `CountOrFractionConverter`, or register them explicitly.

The parameter generator can describe an ordinary concrete setting such as a custom `Waypoint` record without knowing about its converter. The host's catalog determines whether that setting can be saved and rebuilt. Check the portable shape and use `CheckExport` on the instance.

Use `WithConverter` for a converter outside the scanned assemblies or one that needs constructor arguments. For example, a temperature converter could encode a value in kelvin.

```csharp
var hostCatalog = catalog.WithConverter(new KelvinConverter());
```

Use the returned catalog for description, export and construction. Filtering it retains the converter. The original catalog stays unchanged. Register once for the exact declared type, using the underlying type for nullable values. The library handles null. Built-in and discovered conversions cannot be replaced. Derived catalogs share converter instances, so keep them thread-safe. Signal invalid values with `ArgumentException`, `InvalidOperationException`, `FormatException`, `OverflowException` or `KeyNotFoundException`. The checks report those errors at the setting path. Other exceptions, including cancellation, propagate.

## Authoring and limits

A handwritten configuration can participate through its static parameter declarations and a public constructor. Use properties for required inputs. Required fields are unsupported. Match constructor argument names to the declared parameters, ignoring case. An argument with a name of its own, such as `childMutators`, names the parameter it initializes with `[ConfigurationArgument(nameof(ChildOperators))]`. `catalog.Validate()` reports an attribute that names no declared parameter or one the argument cannot receive. Mark the concrete record with `[Configuration("stable-id")]`. The optional [parameter generator](/contributing/architecture/operator-implementation#optional-parameter-generation) can supply the declarations. Generating them alone leaves the type out of discovery.

Use trusted assemblies. Constructing a configuration invokes the selected type's code, including its default initializers. Restrict the catalog before calling `Build`.

Discovery alone does not ensure every setting can be saved. For example, callbacks and cancellation tokens are runtime dependencies. The reader supports selected configuration types, built-in and registered conversions, and type arguments chosen by name. It does not migrate versions or reconstruct arbitrary problems, datasets or experiments.
