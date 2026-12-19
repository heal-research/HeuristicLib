# Configuration document prototype

This standalone test project explores [#9](https://github.com/heal-research/HeuristicLib/issues/9) and [#109](https://github.com/heal-research/HeuristicLib/issues/109). It references the existing core library. The solution and shipping packages do not include it.

Run from the repository root with the SDK selected by `global.json`.

```powershell
dotnet test --project prototypes/ConfigurationDocuments/ConfigurationDocuments.csproj --configuration Release
```

## Edit a draft

A document can be opened before a host knows the type or has all required settings. Collection expressions construct immutable maps. To set a missing leaf, supply its parent first.

```csharp
using HEAL.HeuristicLib.Prototypes.Documents;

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

The envelope contains a positive integer `version`, a `root` definition and optional named `definitions`. A definition has a `type` and optional `parameters`. A link uses `{"$ref":"mutation"}`. The writer sorts keys ordinally and escapes structured data containing reserved fields with `$data`. Unknown configuration types and settings survive editing. Extra envelope fields and duplicate keys are errors.

Integers within JavaScript's safe range and finite nonintegral doubles use JSON numbers. The writer tags integral doubles (including negative zero) and nonfinite doubles with `$real`, larger integers with `$integer` and decimals with `$decimal`. For example, `1` and `{"$real":"1"}` preserve the count and fraction alternatives even after a JavaScript client rewrites the JSON. These tags are experimental. A version number is preserved without applying migrations.

## Discover and construct

Only public configuration types that declare their own `[Configuration("id")]` participate. A derived configuration needs its own identifier. A host selects the assemblies to scan and can restrict the resulting catalog with `Where`. Discovery passes identifiers and types to the catalog. Construction never looks up an assembly or CLR type name supplied by the document.

Complete the draft above inside this project with the following code, importing `HEAL.HeuristicLib.Algorithms` and `HEAL.HeuristicLib.Encodings.RealVectors`.

```csharp
var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
var complete = opened
    .WithParameterValue("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator"))
    .WithParameterValue("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover"))
    .WithParameterValue("MaximumGenerations", 8);

var algorithm = catalog.Build<GeneticAlgorithm<RealVector>>(complete);
var saved = ConfigurationJson.Write(catalog.Export(algorithm));
var reloaded = catalog.Build<IAlgorithm<RealVector>>(ConfigurationJson.Read(saved));
```

Construction uses the requested slot to infer type arguments. It checks declared parameters, required properties and public constructors. Omitted optional settings take their C# defaults. Export writes the effective settings and assigns local identifiers to repeated references. The example uses explicit operators because the problem may have no recommendations. Execution compatibility still depends on the problem and the normal run validation.

## Compare authoring and construction

The [generator](../ConfigurationGeneration/ConfigurationGenerator.cs) runs only in the prototype projects. It supplies an internal `[Parameter]` attribute. The first marked property on an opted-in record enables generation. A configuration with handwritten declarations such as `ConsumerOffset` can still participate unchanged.

The [consumer example](../ConfigurationConsumer/TaggedTournament.cs) adds one setting to a generic library selector. This is the entire declaration.

```csharp
[Configuration("Consumer.TaggedTournament")]
public sealed partial record TaggedTournament<TCandidate> : TournamentSelector<TCandidate>
{
    public TaggedTournament(int tournamentSize)
        : base(tournamentSize)
    {
    }

    [Parameter]
    public required string Label { get; init; }
}
```

The generated partial record supplies a typed `LabelParameter`, the static list of local parameters and an override that includes the base parameters. The host infers `TCandidate` from the requested slot. It finds `TournamentSize` on the base, passes that value to the constructor and sets `Label` through the generated descriptor. The consumer assembly has no dependency on the document reader.

The [construction tests](GeneratedConstructionTests.cs) use the same documents and configuration types for two paths.

- `Build<T>` reflects over constructors, required properties and static parameter lists. Both handwritten and generated descriptors work. The reader invokes the constructor before applying any remaining required properties through immutable updates. A constructor alone therefore does not produce the final configuration in this path.
- `BuildGenerated<T>` first tries a generated C# constructor call with a required member initializer. It applies optional settings only when supplied, preserving defaults without copying their expressions. Direct calls cover non-generic records without a base record in the assembly containing `ConfigurationInputs`. Other nodes use the existing reader. One test disables fallback for an entire graph to exercise both generated factories.

Both paths share catalog filtering, generic binding, reference identity, value conversion and export. The experiment still uses reflection for discovery. The direct factory does not solve dispatch to an arbitrary closed generic type or a separately compiled consumer assembly.

Generation here requires a top-level public sealed partial record. Supported slots are simple scalar settings and individual configuration children. For participating records, diagnostic `CFG001` rejects unsupported shapes such as an unmarked public init property, a list or a hidden base setting. Direct factories also require one public constructor with mandatory arguments matching the property names and types. A fully unmarked type remains outside this check, so generation cannot replace the completeness checks discussed in [#25](https://github.com/heal-research/HeuristicLib/issues/25).

### How much is repetitive?

Run the [source inventory](../ParameterInventory.cs) from the repository root. Omit `-- --exceptions` for totals alone.

```powershell
dotnet run --file prototypes/ParameterInventory.cs -- --exceptions
```

At `20a35bb7`, the scan found 282 static descriptor properties in 129 type declarations across `src`. Of those properties, 263 used a matching `nameof`, getter and single-property `with` expression without further customization. They occupied 526 lines excluding comments. In 112 type declarations every descriptor followed this pattern. Of the 129 declarations, 124 override `GetParameters()` and 86 are generic. Those groups overlap.

These are syntax counts. They cannot establish that a property is portable, that its type fits this generator or that the constructor can be inferred. For example, `SharingAlgorithm.Shared` references nodes that live elsewhere, whereas `CycleAlgorithm.Algorithms` contains child positions. `ObjectiveProjectingSelector.Selector` changes the child's execution and search space. Keep these semantics explicit.

**Recommendation for discussion.** Keep typed parameter declarations as the shared contract. Use the same construction conventions for authored and generated declarations. Keep completeness diagnostics independent of opt-in and use code fixes for repetitive declarations under the current contributor rules. An optional generator could remove repeated declaration maintenance for consumers willing to use partial records. A production generator, reflection boundary or change to the authoring rules needs a separate decision.

## Boundaries of the experiment

The core package contains `ValueMap`, the attribute and a representative set of declarations. Reflection, the JSON representation and the catalog are confined to this standalone experiment. The document API uses the public path parser and reads back the validated text because the parsed steps are internal to core.

[Document workflow tests](DocumentWorkflowTests.cs) exercise shared references and observation choices against real runs. [Generic binding tests](GenericBindingTests.cs) keep incomplete bindings as data until the CLR can check all constraints. The prototype handles the selected configuration types, value conversions and observation choices. It does not cover arbitrary generic strategies, version migrations, experiment definitions, datasets or runtime dependencies.
