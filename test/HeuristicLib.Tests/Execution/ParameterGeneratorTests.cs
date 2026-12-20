using HEAL.HeuristicLib.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace HEAL.HeuristicLib.Tests.Execution;

public sealed class ParameterGeneratorTests
{
    private const string Consumer = "ParameterGeneratorConsumer";

    private const string Preamble = """
        using System.Collections.Generic;
        using HEAL.HeuristicLib.Execution;
        using HEAL.HeuristicLib.Numerics;
        using HEAL.HeuristicLib.Operators;

        namespace Consumer;

        public sealed record Leaf : IConfigurationNode;

        """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    private static readonly CSharpCompilationOptions CompilationOptions =
        new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);

    private static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(IConfigurationNode).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(static path => MetadataReference.CreateFromFile(path))
    ];

    // Each valid source ends with a typed use of the generated members, which compiles only with the expected kinds
    // and types.
    [Fact]
    public void MarkedRecord_GetsTypedParametersWithoutConfigurationAttribute()
    {
        ShouldGenerateCleanly("""
            public enum Mode { Fast, Exact }

            public sealed partial record Settings : IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }

                [Parameter]
                public int? Limit { get; init; }

                [Parameter]
                public Mode Search { get; init; }

                [Parameter]
                public CountOrFraction Share { get; init; }

                [Parameter]
                public required string Label { get; init; }

                [Parameter]
                public required IConfigurationNode Child { get; init; }

                [Parameter]
                public Leaf? Fallback { get; init; }

                // Without an init accessor it needs no mark and is no parameter.
                public double Half => Rate / 2;
            }

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared(Settings settings)
                {
                    SettingParameter<Settings, double> rate = Settings.RateParameter;
                    SettingParameter<Settings, int?> limit = Settings.LimitParameter;
                    SettingParameter<Settings, Mode> search = Settings.SearchParameter;
                    SettingParameter<Settings, CountOrFraction> share = Settings.ShareParameter;
                    SettingParameter<Settings, string> label = Settings.LabelParameter;
                    Parameter<Settings, IConfigurationNode> child = Settings.ChildParameter;
                    Parameter<Settings, Leaf?> fallback = Settings.FallbackParameter;
                    return [rate, limit, search, share, label, child, fallback,
                        .. Settings.Parameters, .. settings.GetParameters()];
                }
            }
            """);
    }

    [Fact]
    public void PositionalGenericRecord_GetsTypedParameters()
    {
        ShouldGenerateCleanly("""
            public partial record Repeat<TCandidate>(
                [property: Parameter] int Rounds,
                [property: Parameter] IOperator<Selection, TCandidate> Selector) : IConfigurationNode;

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared<TCandidate>(Repeat<TCandidate> repeat)
                {
                    SettingParameter<Repeat<TCandidate>, int> rounds = Repeat<TCandidate>.RoundsParameter;
                    Parameter<Repeat<TCandidate>, IOperator<Selection, TCandidate>> selector =
                        Repeat<TCandidate>.SelectorParameter;
                    return [rounds, selector, .. Repeat<TCandidate>.Parameters, .. repeat.GetParameters()];
                }
            }
            """);
    }

    [Theory]
    [InlineData("Consumer.Tagged`1", "TournamentSelector")] // library base with hand-written declarations
    [InlineData("Consumer.Scaled", "Sized")] // generated base in the same compilation
    public void DerivedRecord_ExtendsTheBaseGetParameters(string derived, string declaringBase)
    {
        var output = ShouldGenerateCleanly("""
            public sealed partial record Tagged<TCandidate> : TournamentSelector<TCandidate>
            {
                public Tagged(int tournamentSize)
                    : base(tournamentSize)
                {
                }

                [Parameter]
                public required string Label { get; init; }
            }

            public abstract partial record Sized : IConfigurationNode
            {
                [Parameter]
                public int Size { get; init; }
            }

            public sealed partial record Scaled : Sized
            {
                [Parameter]
                public double Factor { get; init; }
            }

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared(Tagged<int> tagged, Scaled scaled)
                {
                    SettingParameter<Tagged<int>, string> label = Tagged<int>.LabelParameter;
                    SettingParameter<Scaled, double> factor = Scaled.FactorParameter;
                    return [label, factor, .. Tagged<int>.Parameters, .. tagged.GetParameters(),
                        .. Scaled.Parameters, .. scaled.GetParameters()];
                }
            }
            """);

        var getParameters = output.GetTypeByMetadataName(derived).ShouldNotBeNull()
            .GetMembers("GetParameters").OfType<IMethodSymbol>().ShouldHaveSingleItem();
        var inherited = getParameters.OverriddenMethod.ShouldNotBeNull();
        inherited.ContainingType.Name.ShouldBe(declaringBase);
        // Calling the base adds the inherited declarations, also those further up the hierarchy.
        Calls(output, getParameters, inherited).ShouldBeTrue();
    }

    [Fact]
    public void RecordsWithoutMarkedProperties_StayAsDeclared()
    {
        var output = ShouldGenerateCleanly("""
            [Configuration("Consumer.Manual")]
            public sealed record Manual : IConfigurationNode
            {
                public int Size { get; init; }

                public static SettingParameter<Manual, int> SizeParameter { get; } =
                    new(nameof(Size), static manual => manual.Size,
                        static (manual, value) => manual with { Size = value });

                public static IReadOnlyList<IParameter> Parameters { get; } = [SizeParameter];

                public IReadOnlyList<IParameter> GetParameters() => Parameters;
            }

            // An attribute other than [Parameter] does not opt in.
            public sealed partial record Ordinary(
                [property: System.ComponentModel.Description("Unmarked")] int Size) : IConfigurationNode;
            """);

        ShouldStayAsDeclared(output, "Manual");
        ShouldStayAsDeclared(output, "Ordinary");
    }

    [Fact]
    public void RecordSplitAcrossFiles_GetsOneDeclarationSet()
    {
        ShouldGenerateCleanly(Create(Preamble + """
            public sealed partial record Settings : IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }
            }
            """, """
            using System.Collections.Generic;
            using HEAL.HeuristicLib.Execution;

            namespace Consumer;

            public sealed partial record Settings
            {
                [Parameter]
                public int Limit { get; init; }
            }

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared(Settings settings)
                {
                    SettingParameter<Settings, double> rate = Settings.RateParameter;
                    SettingParameter<Settings, int> limit = Settings.LimitParameter;
                    return [rate, limit, .. Settings.Parameters, .. settings.GetParameters()];
                }
            }
            """));
    }

    // Each assembly embeds its generated attribute, so a friend that also generates binds [Parameter] to its own copy
    // instead of reporting CS0436 for the one visible through InternalsVisibleTo.
    [Fact]
    public void InternalsVisibleToFriend_GeneratesWithItsOwnAttribute()
    {
        var (library, diagnostics) = Run(Create($$"""
            using System.Runtime.CompilerServices;
            using HEAL.HeuristicLib.Execution;

            [assembly: InternalsVisibleTo("{{Consumer}}")]

            namespace Library;

            public abstract partial record Sized : IConfigurationNode
            {
                [Parameter]
                public int Size { get; init; }
            }
            """).WithAssemblyName("ParameterGeneratorLibrary"));
        diagnostics.ShouldBeEmpty();
        ShouldCompileCleanly(library);
        using var image = new MemoryStream();
        library.Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success.ShouldBeTrue();

        ShouldGenerateCleanly("""
            public sealed partial record Scaled : Library.Sized
            {
                [Parameter]
                public double Factor { get; init; }
            }

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared(Scaled scaled)
                {
                    SettingParameter<Library.Sized, int> size = Library.Sized.SizeParameter;
                    SettingParameter<Scaled, double> factor = Scaled.FactorParameter;
                    return [size, factor, .. Scaled.Parameters, .. scaled.GetParameters()];
                }
            }
            """, MetadataReference.CreateFromImage(image.ToArray()));
    }

    // Results compare by value, so an edit outside a record reuses its generated source instead of regenerating it.
    [Fact]
    public void EditOutsideMarkedRecords_ReusesGeneratedSources()
    {
        var compilation = Create(Preamble + """
            public sealed partial record Settings : IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }
            }
            """, "namespace Consumer; public static class Unrelated { public const int Value = 1; }");
        var token = TestContext.Current.CancellationToken;
        var unrelated = compilation.SyntaxTrees.Last();
        var edited = compilation.ReplaceSyntaxTree(unrelated, CSharpSyntaxTree.ParseText(
            "namespace Consumer; public static class Unrelated { public const int Value = 2; }", ParseOptions, cancellationToken: token));

        var driver = Driver(trackSteps: true).RunGenerators(compilation, token).RunGenerators(edited, token);

        var outputs = driver.GetRunResult().Results.ShouldHaveSingleItem().TrackedOutputSteps
            .SelectMany(static steps => steps.Value).SelectMany(static step => step.Outputs).ToArray();
        outputs.ShouldNotBeEmpty();
        outputs.ShouldAllBe(output => output.Reason == IncrementalStepRunReason.Cached);
    }

    // Each shape breaks one rule, and the report names the declaration to change.
    [Theory]
    [InlineData(InvalidShape.UnmarkedInitProperty, "Label")]
    [InlineData(InvalidShape.NotPartial, "Settings")]
    [InlineData(InvalidShape.ConfigurationList, "Children")]
    [InlineData(InvalidShape.HiddenBaseProperty, "TournamentSize")]
    [InlineData(InvalidShape.ManualDescriptor, "RateParameter")]
    [InlineData(InvalidShape.ManualGetParameters, "GetParameters")]
    public void InvalidShape_ReportsHLib0009WithoutGenerating(InvalidShape shape, string declaration)
    {
        var (output, diagnostics) = Generate(InvalidSource(shape));

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("HLib0009");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
        diagnostic.Location.SourceTree.ShouldBeSameAs(output.SyntaxTrees.First());
        diagnostic.GetMessage().ShouldContain(declaration);
        // Leaving the record as declared keeps follow-up compiler errors from burying the report.
        ShouldStayAsDeclared(output, "Settings");
        ShouldCompileCleanly(output);
    }

    private static string InvalidSource(InvalidShape shape)
    {
        return shape switch
        {
            InvalidShape.UnmarkedInitProperty => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    public string Label { get; init; } = "";
                }
                """,
            InvalidShape.NotPartial => """
                public sealed record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }
                }
                """,
            InvalidShape.ConfigurationList => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public required IReadOnlyList<Leaf> Children { get; init; }
                }
                """,
            InvalidShape.HiddenBaseProperty => """
                public sealed partial record Settings<TCandidate> : TournamentSelector<TCandidate>
                {
                    public Settings()
                        : base(2)
                    {
                    }

                    [Parameter]
                    public new int TournamentSize { get; init; }
                }
                """,
            InvalidShape.ManualDescriptor => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    public static SettingParameter<Settings, double> RateParameter { get; } =
                        new(nameof(Rate), static settings => settings.Rate,
                            static (settings, value) => settings with { Rate = value });
                }
                """,
            InvalidShape.ManualGetParameters => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    public IReadOnlyList<IParameter> GetParameters() => [];
                }
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null)
        };
    }

    public enum InvalidShape
    {
        UnmarkedInitProperty,
        NotPartial,
        ConfigurationList,
        HiddenBaseProperty,
        ManualDescriptor,
        ManualGetParameters
    }

    private static CSharpCompilation Create(params string[] sources) =>
        CSharpCompilation.Create(
            Consumer, sources.Select(static source => CSharpSyntaxTree.ParseText(source, ParseOptions)), References,
            CompilationOptions);

    private static GeneratorDriver Driver(bool trackSteps = false) =>
        CSharpGeneratorDriver.Create(
            [new ParameterGenerator().AsSourceGenerator()], parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackSteps));

    private static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics) Run(Compilation compilation)
    {
        Driver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, diagnostics);
    }

    private static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics) Generate(string source) =>
        Run(Create(Preamble + source));

    private static Compilation ShouldGenerateCleanly(string source, params MetadataReference[] friends) =>
        ShouldGenerateCleanly(Create(Preamble + source).AddReferences(friends));

    private static Compilation ShouldGenerateCleanly(Compilation compilation)
    {
        var (output, diagnostics) = Run(compilation);
        diagnostics.ShouldBeEmpty();
        ShouldCompileCleanly(output);
        return output;
    }

    // Warnings count in consumer and generated source, where a nullability mismatch of a typed use shows up.
    private static void ShouldCompileCleanly(Compilation output)
    {
        output.GetDiagnostics()
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error ||
                (diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Location.IsInSource))
            .ShouldBeEmpty();
    }

    // The generator added no partial declaration to the type.
    private static void ShouldStayAsDeclared(Compilation output, string type)
    {
        output.GetSymbolsWithName(type, SymbolFilter.Type).ShouldHaveSingleItem()
            .DeclaringSyntaxReferences.ShouldHaveSingleItem();
    }

    private static bool Calls(Compilation compilation, IMethodSymbol caller, IMethodSymbol callee)
    {
        var body = caller.DeclaringSyntaxReferences.Single().GetSyntax();
        var model = compilation.GetSemanticModel(body.SyntaxTree);
        return body.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(call => model.GetSymbolInfo(call).Symbol?.OriginalDefinition)
            .Any(called => SymbolEqualityComparer.Default.Equals(called, callee.OriginalDefinition));
    }
}
