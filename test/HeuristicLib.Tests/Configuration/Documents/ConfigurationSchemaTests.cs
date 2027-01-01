using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using Shape = HEAL.HeuristicLib.Configuration.ParameterShape;

namespace HEAL.HeuristicLib.Tests.Configuration;

// The schema must accept every document that the catalog can build, and reject the mistakes that it can describe.
public sealed class ConfigurationSchemaTests
{
    private static readonly ConfigurationCatalog Library = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationCatalog Consumer = ConfigurationCatalog.Discover(typeof(ConfigurationSchemaTests).Assembly);

    private static readonly ExecutionSignature Bounded =
        ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

    // Gaussian mutation needs bounds, which this execution does not promise.
    private static readonly ExecutionSignature Broad =
        ExecutionSignature.For<ISearchSpace<RealVector>, IProblem<RealVector, ISearchSpace<RealVector>>, PopulationState<RealVector>>();

    private const string Gaussian = """{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1}}""";

    private static GeneticAlgorithm<RealVector> Algorithm => GeneticAlgorithm.Create(
        new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1, 0.1), maximumGenerations: 4);

    // An inline graph, a shared child in definitions, a reference list and a type argument that only the children determine.
    public static TheoryData<IAlgorithm<RealVector>> Searches
    {
        get
        {
            var shared = Algorithm;
            var pipeline = new PipelineOperator<Mutation, RealVector>([shared.Mutator, new GaussianMutator(0.5, 2.0)]);
            return
            [
                shared with { Elites = 0.05 },
                shared with { Mutator = pipeline },
                CycleAlgorithm.Create(shared, shared with { PopulationSize = 12 }).Sharing(shared.Mutator)
            ];
        }
    }

    [Theory]
    [MemberData(nameof(Searches), DisableDiscoveryEnumeration = true)]
    public void AnExportedSearchSatisfiesTheSchemaOfEveryRootItBuildsFor(IAlgorithm<RealVector> search)
    {
        var document = ConfigurationJson.Write(Library.Export(search));

        Accepts(Library.ToJsonSchema<IAlgorithm<RealVector>>(), document).ShouldBeTrue();
        Accepts(Library.ToJsonSchema<IAlgorithm<RealVector, PopulationState<RealVector>>>(Bounded), document).ShouldBeTrue();
        Accepts(Library.ToJsonSchema(search.GetType()), document).ShouldBeTrue();
        Accepts(Library.ToJsonSchema<IOperator<Mutation, RealVector>>(), document).ShouldBeFalse();
    }

    [Theory]
    [InlineData("a misspelled setting", """ "Mutator":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrenght":0.1}} """)]
    [InlineData("a missing required setting", """ "Mutator":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1}} """)]
    [InlineData("no settings where some are required", """ "Mutator":{"type":"RealVector.GaussianMutator"} """)]
    [InlineData("a setting of the wrong kind", """ "Mutator":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":"high"}} """)]
    [InlineData("a component of another role", """ "Mutator":{"type":"TournamentSelector","parameters":{"TournamentSize":2}} """)]
    [InlineData("a component for other candidates", """ "Mutator":{"type":"Permutation.SwapMutator"} """)]
    [InlineData("an unknown component", """ "Mutator":{"type":"Mutator"} """)]
    [InlineData("a missing child", """ "PopulationSize":10 """)]
    [InlineData("null for a required child", """ "Mutator":null """)]
    public void ATypicalMistakeIsRejected(string mistake, string mutator)
    {
        var schema = Library.ToJsonSchema<IAlgorithm<RealVector>>();

        Accepts(schema, Search($"\"Mutator\":{Gaussian}")).ShouldBeTrue();
        Accepts(schema, Search(mutator)).ShouldBeFalse(mistake);
    }

    [Theory]
    [InlineData("""{"version":1,"root":{"$ref":"a"},"definitions":{"a":{"type":"Counter"}}}""", false)]
    [InlineData("""{"version":2,"root":{"type":"Counter"}}""", false)]
    [InlineData("""{"root":{"type":"Counter"}}""", false)]
    [InlineData("""{"version":1,"root":{"type":"Counter"},"other":1}""", false)]
    [InlineData("""{"version":1,"root":{"type":"Counter"},"definitions":{"a":{"other":1}}}""", false)]
    // A check does not look into a definition without a use.
    [InlineData("""{"version":1,"root":{"type":"Counter"},"definitions":{"a":{"type":"Unknown","parameters":{"b":1}}}}""", true)]
    public void TheEnvelopeFollowsTheDocumentFormat(string document, bool accepted)
    {
        Accepts(Library.ToJsonSchema<IConfigurationNode>(), document).ShouldBe(accepted);
        Checks(Library, document, typeof(IConfigurationNode)).ShouldBe(accepted);
    }

    // Every form that the format reference permits for a setting type, and a value of another kind.
    [Theory]
    [InlineData(typeof(bool), "true", true)]
    [InlineData(typeof(bool), "\"true\"", false)]
    [InlineData(typeof(string), "\"\"", true)]
    [InlineData(typeof(string), "1", false)]
    [InlineData(typeof(int), "5", true)]
    [InlineData(typeof(ulong), """{"$integer":"18446744073709551615"}""", true)]
    [InlineData(typeof(int), "0.5", false)]
    [InlineData(typeof(int), """{"$real":"5"}""", false)]
    [InlineData(typeof(double), "0.5", true)]
    [InlineData(typeof(double), "5", true)]
    [InlineData(typeof(double), """{"$real":"NaN"}""", true)]
    [InlineData(typeof(double), """{"$integer":"5"}""", true)]
    [InlineData(typeof(double), """{"$decimal":"0.5"}""", false)]
    [InlineData(typeof(double), "null", false)]
    [InlineData(typeof(double?), "null", true)]
    [InlineData(typeof(double?), "0.5", true)]
    [InlineData(typeof(decimal), """{"$decimal":"0.5"}""", true)]
    [InlineData(typeof(decimal), "5", true)]
    [InlineData(typeof(decimal), """{"$integer":"5"}""", true)]
    [InlineData(typeof(decimal), "0.5", false)]
    [InlineData(typeof(DayOfWeek), "\"Monday\"", true)]
    [InlineData(typeof(DayOfWeek), "\"monday\"", false)]
    [InlineData(typeof(DayOfWeek), "1", false)]
    public void ASettingAcceptsTheFormsOfItsType(Type setting, string value, bool accepted)
    {
        var root = typeof(ScalarSettingTests.ScalarSetting<>).MakeGenericType(setting);
        var document = Document(Definition("Scalar.Setting", "Value", value));

        Accepts(Consumer.ToJsonSchema(root), document).ShouldBe(accepted);
        Checks(Consumer, document, root).ShouldBe(accepted);
    }

    public static TheoryData<Shape, string, bool> ConvertedValues
    {
        get
        {
            var reals = new Shape.Sequence(new Shape.Real());
            var either = new Shape.Choice([("Name", new Shape.Text()), ("Values", reals)]);
            var data = new Shape.Object([("Rate", new Shape.Real()), ("type", new Shape.Text())]);
            return new()
            {
                { reals, "[]", true },
                { reals, "[1,0.5]", true },
                { reals, "[1,true]", false },
                { reals, "1", false },
                { either, "\"a\"", true },
                { either, "[0.5]", true },
                { either, "0.5", false },
                // The converter knows which fields it needs, which others it ignores and which may be null.
                { data, """{"Rate":1}""", true },
                { data, """{"Rate":null,"Extra":1}""", true },
                { data, """{"Rate":"high"}""", false },
                { data, "1", false },
                // A document stores data with a reserved key only inside the wrapper.
                { data, """{"$data":{"Rate":1,"type":"fast"}}""", true },
                { data, """{"$data":{"Rate":"high"}}""", false },
                { data, """{"Rate":1,"type":"fast"}""", false },
                { new Shape.Unknown(), """{"a":[1,null]}""", true }
            };
        }
    }

    [Theory]
    [MemberData(nameof(ConvertedValues), DisableDiscoveryEnumeration = true)]
    public void AConvertedSettingAcceptsWhatItsShapeDescribes(Shape shape, string value, bool accepted)
    {
        var schema = Consumer.WithConverter(new DescribingConverter(shape)).ToJsonSchema<CoolingOffset>();

        Accepts(schema, Document(Definition("Consumer.CoolingOffset", "Start", value))).ShouldBe(accepted);
    }

    // No document can hold a delegate, so a component that needs one is not offered and an optional one can only be null.
    [Theory]
    [InlineData("""{"type":"Schema.NeedsCallback"}""", false)]
    [InlineData("""{"type":"Schema.NeedsCallback","parameters":{"Callback":1}}""", false)]
    [InlineData("""{"type":"Schema.TakesCallback"}""", true)]
    [InlineData("""{"type":"Schema.TakesCallback","parameters":{"Callback":null}}""", true)]
    [InlineData("""{"type":"Schema.TakesCallback","parameters":{"Callback":1}}""", false)]
    public void ARuntimeOnlyInputTakesNoValue(string root, bool accepted)
    {
        var document = Document(root);

        Accepts(Consumer.ToJsonSchema<IConfigurationNode<IAdaptation>>(), document).ShouldBe(accepted);
        Checks(Consumer, document, typeof(IConfigurationNode<IAdaptation>)).ShouldBe(accepted);
    }

    [Fact]
    public void AnExecutionExcludesTheComponentsThatRejectIt()
    {
        var document = Search($"\"Mutator\":{Gaussian}");

        Accepts(Library.ToJsonSchema<IAlgorithm<RealVector>>(Bounded), document).ShouldBeTrue();
        Accepts(Library.ToJsonSchema<IAlgorithm<RealVector>>(Broad), document).ShouldBeFalse();
    }

    // Only the first owner is known to pass its execution on. The others run the mutator with bounds.
    [Theory]
    [InlineData(typeof(PassingOwner), "Schema.Passing", false)]
    [InlineData(typeof(MappingOwner), "Schema.Mapping", true)]
    [InlineData(typeof(OverridingOwner), "Schema.Overriding", true)]
    public void AnExecutionDoesNotNarrowASlotThatRunsUnderAnotherOne(Type owner, string id, bool accepted)
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ConfigurationSchemaTests).Assembly);
        var document = Document(Definition(id, "Mutator", Gaussian));

        Accepts(catalog.ToJsonSchema(owner, Broad), document).ShouldBe(accepted);
        Accepts(catalog.ToJsonSchema(owner, Bounded), document).ShouldBeTrue();
        Broad.Supports(catalog.Build(ConfigurationJson.Read(document), owner)).ShouldBe(accepted);
    }

    // Each level asks for a type that nests its argument once more, so listing every slot type would never end.
    [Theory]
    [InlineData("Schema.ListNest")]
    [InlineData("Schema.ArrayNest")]
    public void ASlotTypeThatGrowsWithEachLevelStaysFiniteAndAcceptsDeepDocuments(string id)
    {
        var root = Enumerable.Range(0, 12).Aggregate($$"""{"type":"{{id}}"}""", (inner, _) => Definition(id, "Inner", inner));
        var document = Document(root);

        Accepts(Consumer.ToJsonSchema<INest<int>>(), document).ShouldBeTrue();
        Checks(Consumer, document, typeof(INest<int>)).ShouldBeTrue();
    }

    // The seed settles the owner's type argument, so only the whole document shows that the second child fits.
    [Theory]
    [InlineData("Schema.Batched", "Batch", "Schema.IntegerBatch")]
    [InlineData("Schema.Read", "Reader", "Schema.IntegerReader")]
    public void AChildThatASiblingMakesFitIsAccepted(string owner, string slot, string child)
    {
        var document = Document($$"""
            {"type":"{{owner}}","parameters":{"Seed":{"type":"Schema.IntegerSeed"},"{{slot}}":{"type":"{{child}}"} } }
            """);

        Checks(Consumer, document, typeof(IConfigurationNode)).ShouldBeTrue();
        Accepts(Consumer.ToJsonSchema<IConfigurationNode>(), document).ShouldBeTrue();
    }

    // The entries are linked by name, and identifiers can hold any character or equal a name that the schema uses itself.
    [Fact]
    public void EveryLinkOfTheSchemaNamesOneCompleteEntry()
    {
        var catalog = Consumer.Where((id, _) => id.StartsWith("Schema.", StringComparison.Ordinal) || id is "reference" or "/~ %");
        var schema = JsonNode.Parse(catalog.ToJsonSchema<IConfigurationNode>())!;
        var entries = schema["$defs"]!.AsObject();

        entries.ShouldAllBe(entry => entry.Value != null && entry.Key.All(character => char.IsAsciiLetterOrDigit(character) || character == '.' || character == '-'));
        Links(schema).Except(entries.Select(entry => $"#/$defs/{entry.Key}")).ShouldBeEmpty();
        foreach (var id in new[] { "reference", "/~ %" })
            Accepts(schema.ToJsonString(), Document($$"""{"type":"{{id}}"}""")).ShouldBeTrue();
    }

    [Fact]
    public void ARootThatNoEntryFitsAcceptsNothing()
    {
        var schema = Library.Where((_, _) => false).ToJsonSchema<IAlgorithm<RealVector>>();

        Accepts(schema, Search($"\"Mutator\":{Gaussian}")).ShouldBeFalse();
    }

    // An editor can fill in a default as it is, so the default must fit the input that declares it.
    [Fact]
    public void EveryDefaultFitsItsInput()
    {
        foreach (var execution in new ExecutionSignature?[] { null, Bounded })
        {
            var schema = JsonNode.Parse(Library.ToJsonSchema<IConfigurationNode>(execution))!;
            var defaults = Inputs(schema).Where(input => input.Schema.ContainsKey("default")).ToArray();

            defaults.Length.ShouldBeGreaterThan(20);
            defaults.Where(input => !JsonSchemaEvaluator.Accepts(input.Schema, input.Schema["default"], schema)).Select(input => input.Name).ShouldBeEmpty();
        }
    }

    [Fact]
    public void AComponentAndItsInputsCarryTheirTextsAndDefaults()
    {
        var schema = JsonNode.Parse(Library.ToJsonSchema<IAlgorithm<RealVector>>(Bounded))!;
        var description = Library.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>();
        var inputs = Inputs(schema).Where(input => input.Component == "GeneticAlgorithm").ToDictionary(input => input.Name, input => input.Schema);

        schema["$defs"]!["GeneticAlgorithm"]!["description"]!.GetValue<string>().ShouldBe(description.Description);
        inputs.ShouldAllBe(input => input.Value["description"]!.GetValue<string>() == description.Parameters[input.Key].Description);
        inputs["PopulationSize"]["default"]!.ToJsonString().ShouldBe("100");
        inputs["Selector"]["default"]!.ToJsonString().ShouldBe("""{"type":"TournamentSelector","parameters":{"TournamentSize":2}}""");
        inputs["Terminator"].ContainsKey("default").ShouldBeTrue();
        inputs["Terminator"]["default"].ShouldBeNull();
        inputs["Mutator"].ContainsKey("default").ShouldBeFalse();
    }

    // One component must not take the schema away from all others.
    [Theory]
    [InlineData("rejected", false)]
    [InlineData("unpaired surrogate", false)]
    [InlineData("deepest", true)]
    [InlineData("too deep", false)]
    public void OnlyADefaultThatADocumentCannotHoldIsLeftOut(string encoding, bool isWritten)
    {
        ConfigurationValue? encoded = encoding switch
        {
            "unpaired surrogate" => "\ud800",
            // JSON of the configuration system has at most 64 levels, and a document adds three of its own.
            "deepest" => Nested(61),
            "too deep" => Nested(62),
            _ => null
        };
        var catalog = Consumer.WithConverter(new FixedConverter(encoded));

        var schema = JsonNode.Parse(catalog.ToJsonSchema<IConfigurationNode>(), documentOptions: new() { MaxDepth = 128 })!;
        var description = JsonNode.Parse(catalog.Describe("Schema.WarmStart").ToJson())!["parameters"]!.AsArray().ShouldHaveSingleItem()!.AsObject();

        var start = Inputs(schema).Single(input => input.Component == "Schema.WarmStart").Schema;
        start.ContainsKey("$ref").ShouldBeTrue();
        start.ContainsKey("default").ShouldBe(isWritten);
        description.ContainsKey("defaultValue").ShouldBe(isWritten);

        static ConfigurationValue Nested(int levels)
        {
            return Enumerable.Range(1, levels - 1).Aggregate(new ConfigurationValue.Sequence([]), (inner, _) => new ConfigurationValue.Sequence([inner]));
        }
    }

    // JavaScript writes 1.0 as 1, which would select the other alternative.
    [Fact]
    public void AChoiceBetweenAnIntegerAndARealTellsHowToWriteAWholeReal()
    {
        var shape = new Shape.Choice([("Steps", new Shape.Integer()), ("Share", new Shape.Real()), ("Name", new Shape.Text())]);
        var unambiguous = new Shape.Choice([("Share", new Shape.Real()), ("Name", new Shape.Text())]);

        Texts(shape).ShouldBe([null, "`Share`. Write a whole number with a tag, such as `{\"$real\":\"1\"}`, because a plain `1` means `Steps`.", null]);
        Texts(unambiguous).ShouldBe([null, null]);

        static string?[] Texts(Shape shape)
        {
            var schema = JsonNode.Parse(Consumer.WithConverter(new DescribingConverter(shape)).ToJsonSchema<CoolingOffset>())!;
            var start = Inputs(schema).Single(input => input.Name == "Start").Schema;
            return [.. start["anyOf"]!.AsArray().Select(alternative => alternative!["description"]?.GetValue<string>())];
        }
    }

    [Fact]
    public void AnOpenRootTypeIsRejected()
    {
        Should.Throw<ArgumentException>(() => Library.ToJsonSchema(typeof(IAlgorithm<>)));
    }

    private static bool Accepts(string schema, string document) => JsonSchemaEvaluator.Accepts(schema, document);

    private static bool Checks(ConfigurationCatalog catalog, string document, Type root)
    {
        try
        {
            return catalog.CheckBuild(ConfigurationJson.Read(document), root).IsValid;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private static string Document(string root) => $$"""{"version":1,"root":{{root}} }""";

    private static string Definition(string id, string name, string value) => $$"""{"type":"{{id}}","parameters":{"{{name}}":{{value}} } }""";

    private static string Search(string parameter)
    {
        return Document($$"""
            {"type":"GeneticAlgorithm","parameters":{
              "Creator":{"type":"RealVector.UniformDistributedCreator"},"Crossover":{"type":"RealVector.DiscreteCrossover"},{{parameter}} } }
            """);
    }

    private static IEnumerable<(string Component, string Name, JsonObject Schema)> Inputs(JsonNode schema)
    {
        return schema["$defs"]!.AsObject().SelectMany(entry => entry.Value!["properties"]?["parameters"]?["properties"]?.AsObject()
            .Select(input => (entry.Key, input.Key, input.Value!.AsObject())) ?? []);
    }

    // The property named $ref of a reference holds a schema instead of a link.
    private static IEnumerable<string> Links(JsonNode? node)
    {
        return node switch
        {
            JsonObject data => data.SelectMany(field => field is { Key: "$ref", Value: JsonValue link } ? [link.GetValue<string>()] : Links(field.Value)),
            JsonArray list => list.SelectMany(Links),
            _ => []
        };
    }

    private sealed class DescribingConverter(Shape shape) : IConfigurationValueConverter<Temperature>
    {
        public Shape Describe() => shape;

        public ConfigurationValue Encode(Temperature value) => throw new NotSupportedException();

        public Temperature Decode(ConfigurationValue value) => throw new NotSupportedException();
    }

    // Encodes every value alike, or rejects it.
    private sealed class FixedConverter(ConfigurationValue? encoded) : IConfigurationValueConverter<Temperature>
    {
        public Shape Describe() => new Shape.Real();

        public ConfigurationValue Encode(Temperature value) => encoded ?? throw new InvalidOperationException("no such temperature.");

        public Temperature Decode(ConfigurationValue value) => throw new NotSupportedException();
    }

    [Configuration("Schema.WarmStart")]
    public sealed record WarmStart : IConfigurationNode
    {
        public Temperature Start { get; init; }

        public static Parameter<WarmStart, Temperature> StartParameter { get; } =
            new(nameof(Start), static node => node.Start, static (node, value) => node with { Start = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [StartParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Schema.NeedsCallback")]
    public sealed record NeedsCallback(Action Callback) : IConfigurationNode<IAdaptation>
    {
        public static Parameter<NeedsCallback, Action> CallbackParameter { get; } =
            new(nameof(Callback), static node => node.Callback, static (node, value) => node with { Callback = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [CallbackParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        public IAdaptation CreateExecutionNode(ResolutionScope scope) => throw new NotSupportedException();
    }

    [Configuration("Schema.TakesCallback")]
    public sealed record TakesCallback(Action? Callback = null) : IConfigurationNode<IAdaptation>
    {
        public static Parameter<TakesCallback, Action?> CallbackParameter { get; } =
            new(nameof(Callback), static node => node.Callback, static (node, value) => node with { Callback = value }) { IsNullable = true };

        public static IReadOnlyList<IParameter> Parameters { get; } = [CallbackParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        public IAdaptation CreateExecutionNode(ResolutionScope scope) => throw new NotSupportedException();
    }

    [Configuration("Schema.Passing")]
    public sealed record PassingOwner(IOperator<Mutation, RealVector> Mutator) : IConfigurationNode
    {
        public static Parameter<PassingOwner, IOperator<Mutation, RealVector>> MutatorParameter { get; } =
            new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Schema.Mapping")]
    public sealed record MappingOwner(IOperator<Mutation, RealVector> Mutator) : IConfigurationNode
    {
        public static Parameter<MappingOwner, IOperator<Mutation, RealVector>> MutatorParameter { get; } =
            new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value })
            {
                ChildExecution = static _ => Bounded
            };

        public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Schema.Overriding")]
    public sealed record OverridingOwner(IOperator<Mutation, RealVector> Mutator) : IConfigurationNode
    {
        public static Parameter<OverridingOwner, IOperator<Mutation, RealVector>> MutatorParameter { get; } =
            new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        public ExecutionSignature ChildExecution(ExecutionSignature execution) => Bounded;
    }

    public interface INest<T> : IConfigurationNode
    {
        Type ItemType => typeof(T);
    }

    [Configuration("Schema.ListNest")]
    public sealed record ListNest<T>(INest<List<T>>? Inner = null) : INest<T>
    {
        public static Parameter<ListNest<T>, INest<List<T>>?> InnerParameter { get; } =
            new(nameof(Inner), static nest => nest.Inner, static (nest, value) => nest with { Inner = value }) { IsNullable = true };

        public static IReadOnlyList<IParameter> Parameters { get; } = [InnerParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Schema.ArrayNest")]
    public sealed record ArrayNest<T>(INest<T[]>? Inner = null) : INest<T>
    {
        public static Parameter<ArrayNest<T>, INest<T[]>?> InnerParameter { get; } =
            new(nameof(Inner), static nest => nest.Inner, static (nest, value) => nest with { Inner = value }) { IsNullable = true };

        public static IReadOnlyList<IParameter> Parameters { get; } = [InnerParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    public interface ISeed<T> : IConfigurationNode
    {
        Type ItemType => typeof(T);
    }

    public interface IBatch<T> : IConfigurationNode
    {
        Type ItemType => typeof(T);
    }

    public interface IReading<T> : IExecutionNode
    {
        Type ItemType => typeof(T);
    }

    public sealed class IntegerReading : IReading<int>;

    [Configuration("Schema.IntegerSeed")]
    public sealed record IntegerSeed : ISeed<int>;

    [Configuration("Schema.IntegerBatch")]
    public sealed record IntegerBatch : IBatch<int[]>;

    [Configuration("Schema.IntegerReader")]
    public sealed record IntegerReader : IConfigurationNode<IntegerReading>
    {
        public IntegerReading CreateExecutionNode(ResolutionScope scope) => new();
    }

    [Configuration("Schema.Batched")]
    public sealed record BatchedOwner<T>(ISeed<T> Seed, IBatch<T[]> Batch) : IConfigurationNode
    {
        public static Parameter<BatchedOwner<T>, ISeed<T>> SeedParameter { get; } =
            new(nameof(Seed), static owner => owner.Seed, static (owner, value) => owner with { Seed = value });

        public static Parameter<BatchedOwner<T>, IBatch<T[]>> BatchParameter { get; } =
            new(nameof(Batch), static owner => owner.Batch, static (owner, value) => owner with { Batch = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [SeedParameter, BatchParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Schema.Read")]
    public sealed record ReadOwner<T>(ISeed<T> Seed, IConfigurationNode<IReading<T>> Reader) : IConfigurationNode
    {
        public static Parameter<ReadOwner<T>, ISeed<T>> SeedParameter { get; } =
            new(nameof(Seed), static owner => owner.Seed, static (owner, value) => owner with { Seed = value });

        public static Parameter<ReadOwner<T>, IConfigurationNode<IReading<T>>> ReaderParameter { get; } =
            new(nameof(Reader), static owner => owner.Reader, static (owner, value) => owner with { Reader = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [SeedParameter, ReaderParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("reference")]
    public sealed record NamedLikeAnEntry : IConfigurationNode;

    [Configuration("/~ %")]
    public sealed record NamedInSymbols : IConfigurationNode;
}
