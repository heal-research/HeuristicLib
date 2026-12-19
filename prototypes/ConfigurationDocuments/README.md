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

## Optional typed parameter generation

The [generator](../../analyzers/HeuristicLib.Analyzers/ParameterGenerator.cs) runs in projects that reference HLib's analyzer. `[Parameter]` selects generation independently of external discovery. [LocalOffset](../ConfigurationConsumer/LocalOffset.cs) can be edited through a typed descriptor or a path without becoming available to a document.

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

The [construction tests](GeneratedParameterTests.cs) use a single reader for generated and handwritten declarations. It reflects over public constructors, required properties and static parameter lists after binding the requested slot. It applies any remaining settings through typed descriptors. This preserves initializer defaults for omitted values. The object returned by the constructor can still lack required init settings until those updates complete.

The earlier comparison at `e13d3424` also exercised direct generated factories. They handled simple records in the host assembly. Generic types and configurations from other assemblies still needed a binding strategy. Keeping one reader avoids duplicating the construction rules.

### How much is repetitive?

Run the [source inventory](../ParameterInventory.cs) from the repository root. Omit `-- --exceptions` for totals alone.

```powershell
dotnet run --file prototypes/ParameterInventory.cs -- --exceptions
```

At `20a35bb7`, the scan found 282 static descriptor properties in 129 type declarations across `src`. Of those properties, 263 used a matching `nameof`, getter and single-property `with` expression without further customization. They occupied 526 lines excluding comments. In 112 type declarations every descriptor followed this pattern. Of the 129 declarations, 124 override `GetParameters()` and 86 are generic. Those groups overlap.

These are syntax counts. They cannot establish that a property is portable, that its type fits this generator or that the constructor can be inferred. For example, `SharingAlgorithm.Shared` references nodes that live elsewhere, whereas `CycleAlgorithm.Algorithms` contains child positions. `ObjectiveProjectingSelector.Selector` changes the child's execution and search space. Keep these semantics explicit.

## Boundaries of the experiment

The core package contains `ValueMap`, the attribute and a representative set of declarations. Reflection, the JSON representation and the catalog are confined to this standalone experiment. The document API uses the public path parser and reads back the validated text because the parsed steps are internal to core.

[Document workflow tests](DocumentWorkflowTests.cs) exercise shared references and observation choices against real runs. [Generic binding tests](GenericBindingTests.cs) keep incomplete bindings as data until the CLR can check all constraints. The prototype handles the selected configuration types, value conversions and observation choices. It does not cover arbitrary generic strategies, version migrations, experiment definitions, datasets or runtime dependencies.
