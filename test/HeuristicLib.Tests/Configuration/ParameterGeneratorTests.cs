using System.Text.RegularExpressions;
using HEAL.HeuristicLib.Analyzers.Generators;
using HEAL.HeuristicLib.Tests.Architecture;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class ParameterGeneratorTests
{
    private const string Consumer = "ParameterGeneratorConsumer";

    private const string Preamble = """
        using System;
        using System.Collections.Generic;
        using HEAL.HeuristicLib;
        using HEAL.HeuristicLib.Configuration;
        using HEAL.HeuristicLib.Evolutionary;
        using HEAL.HeuristicLib.Numerics;
        using HEAL.HeuristicLib.RealVectors;

        namespace Consumer;

        public sealed record Leaf : IConfigurationNode;

        """;

    // Callers through the interface reach the explicit implementation, never an override of the public method.
    private const string ExplicitBase = """
        public record Explicit : IConfigurationNode
        {
            public virtual IReadOnlyList<IParameter> GetParameters() => [];

            IReadOnlyList<IParameter> IConfigurationNode.GetParameters() => [];
        }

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

    // Each valid source ends with a typed use of the generated members, which compiles only with the expected types.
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
                    Parameter<Settings, double> rate = Settings.RateParameter;
                    Parameter<Settings, int?> limit = Settings.LimitParameter;
                    Parameter<Settings, Mode> search = Settings.SearchParameter;
                    Parameter<Settings, CountOrFraction> share = Settings.ShareParameter;
                    Parameter<Settings, string> label = Settings.LabelParameter;
                    Parameter<Settings, IConfigurationNode> child = Settings.ChildParameter;
                    Parameter<Settings, Leaf?> fallback = Settings.FallbackParameter;
                    return [rate, limit, search, share, label, child, fallback,
                        .. Settings.Parameters, .. settings.GetParameters()];
                }
            }
            """);
    }

    // The attribute overrules the type. A reference without annotations may hold null.
    [Fact]
    public void Descriptors_StateTheNullabilityThatTheTypeDoesNotShow()
    {
        var output = ShouldGenerateCleanly("""
            public sealed partial record Settings : IConfigurationNode
            {
                [Parameter]
                public required Leaf Child { get; init; }

                [Parameter]
                public Leaf? Fallback { get; init; }

                [Parameter]
                public Func<double>? Callback { get; init; }

                [Parameter]
                public int? Limit { get; init; }

                [Parameter(IsNullable = true)]
                public string Normalized { get; init => field = value ?? "none"; } = "none";

                [Parameter(IsNullable = false)]
                public string? Strict { get; init; }

                [Parameter(IsNullable = false)]
                public int? StrictLimit { get; init; }

            #nullable disable
                [Parameter]
                public string Unannotated { get; init; }
            #nullable restore
            }
            """);

        var generated = output.SyntaxTrees.Select(static tree => tree.ToString()).Single(static text => text.Contains("FallbackParameter"));
        Regex.Matches(generated, @"nameof\(@(\w+)\).*IsNullable = true").Select(static match => match.Groups[1].Value)
            .ShouldBe(["Fallback", "Callback", "Normalized", "Unannotated"]);
        Regex.Matches(generated, @"nameof\(@(\w+)\).*IsNullable = false").Select(static match => match.Groups[1].Value)
            .ShouldBe(["StrictLimit"]);
    }

    // The base owns the declaration of an overridden property.
    [Fact]
    public void AnOverriddenProperty_NeedsNoMark()
    {
        ShouldGenerateCleanly("""
            public abstract partial record Shape : IConfigurationNode
            {
                [Parameter]
                public abstract double Rate { get; init; }
            }

            public sealed partial record Settings : Shape
            {
                public override double Rate { get; init; }

                [Parameter]
                public int Size { get; init; }
            }
            """);
    }

    // A consumer cannot change the generated file, so it must not warn there about what the source declares.
    [Theory]
    [InlineData("private static int Parameters => 1;", "[Parameter]")] // no member to hide
    [InlineData("public int Parameters => 1;", "[Parameter]")] // an instance member to hide
    [InlineData("", "[Parameter, Obsolete]")]
    public void GeneratedSource_DoesNotWarn(string member, string attributes)
    {
        ShouldGenerateCleanly($$"""
            public record Shape : IConfigurationNode
            {
                {{member}}
                public virtual IReadOnlyList<IParameter> GetParameters() => [];
            }

            public sealed partial record Settings : Shape
            {
                {{attributes}}
                public double Rate { get; init; }
            }
            """);
    }

    // A type argument can be a reference, which the descriptor of the closed type does not know to be nullable, or a nullable
    // value, which it takes for nullable unless the attribute says otherwise.
    [Fact]
    public void DescriptorsOfTypeParameters_StateTheirNullability()
    {
        var output = ShouldGenerateCleanly("""
            public sealed partial record Settings<TValue> : IConfigurationNode
            {
                [Parameter(IsData = true)]
                public required TValue Plain { get; init; }

                [Parameter(IsData = true)]
                public TValue? Optional { get; init; }

                [Parameter(IsData = true, IsNullable = true)]
                public required TValue Lenient { get; init; }

                [Parameter(IsData = true, IsNullable = false)]
                public required TValue Strict { get; init; }
            }
            """);

        var generated = output.SyntaxTrees.Select(static tree => tree.ToString()).Single(static text => text.Contains("PlainParameter {"));
        Regex.Matches(generated, @"nameof\(@(\w+)\).*IsData = true(.*) \};").Select(static match => match.Groups[1].Value + match.Groups[2].Value)
            .ShouldBe(["Plain", "Optional, IsNullable = true", "Lenient, IsNullable = true", "Strict, IsNullable = false"]);
    }

    // A walk enters the elements of the list and skips what is marked as data.
    [Fact]
    public void ListsOfConfigurations_BecomeChildrenAndMarkedValuesBecomeData()
    {
        var output = ShouldGenerateCleanly("""
            public sealed partial record Settings<TValue> : IConfigurationNode
            {
                [Parameter]
                public ValueArray<Leaf> Leaves { get; init; }

                [Parameter]
                public ValueArray<IOperator<Mutation, TValue>> Mutators { get; init; }

                [Parameter(IsData = true)]
                public required TValue Target { get; init; }

                [Parameter(IsData = true)]
                public IEqualityComparer<TValue>? Comparer { get; init; }

                [Parameter(IsData = false)]
                public double Rate { get; init; }
            }

            file static class Usage
            {
                public static ParameterPath First()
                {
                    Parameter<Settings<int>, ValueArray<Leaf>> leaves = Settings<int>.LeavesParameter;
                    return leaves.At(0);
                }
            }
            """);

        var generated = output.SyntaxTrees.Select(static tree => tree.ToString()).Single(static text => text.Contains("LeavesParameter {"));
        Regex.Matches(generated, @"nameof\(@(\w+)\).*\)( \{ .* \})?;").Select(static match => match.Groups[1].Value + match.Groups[2].Value)
            .ShouldBe(["Leaves", "Mutators", "Target { IsData = true }", "Comparer { IsData = true, IsNullable = true }", "Rate"]);
    }

    // The record supplies the descriptors that the generator cannot write, and the list keeps the order of the properties.
    [Fact]
    public void HandwrittenDescriptors_ReplaceTheGeneratedOnes()
    {
        var output = ShouldGenerateCleanly("""
            public partial record Settings<TValue>([property: Parameter] int Size) : IConfigurationNode
            {
                [Parameter]
                public ValueArray<IConfigurationNode> Watched { get; init; }

                public static ReferenceParameter<Settings<TValue>> WatchedParameter { get; } =
                    new(nameof(Watched), static settings => settings.Watched,
                        static (settings, value) => settings with { Watched = value.ToValueArray() });

                [Parameter]
                public Leaf? Fallback { get; init; }

                [Parameter]
                public required TValue Value { get; init; }

                public static Parameter<Settings<TValue>, TValue> ValueParameter { get; } =
                    new(nameof(Value), static settings => settings.Value,
                        static (settings, value) => settings with { Value = value }) { IsData = true };
            }

            public sealed partial record Derived<TValue>(int Size, [property: Parameter] double Rate) : Settings<TValue>(Size);

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared(Derived<int> derived)
                {
                    Parameter<Settings<int>, int> size = Settings<int>.SizeParameter;
                    ReferenceParameter<Settings<int>> watched = Settings<int>.WatchedParameter;
                    Parameter<Settings<int>, Leaf?> fallback = Settings<int>.FallbackParameter;
                    Parameter<Settings<int>, int> value = Settings<int>.ValueParameter;
                    return [size, watched, fallback, value, .. Settings<int>.Parameters, .. derived.GetParameters()];
                }
            }
            """);

        var generated = output.SyntaxTrees.Select(static tree => tree.ToString()).Single(static text => text.Contains("FallbackParameter {"));
        generated.ShouldNotContain("WatchedParameter {");
        generated.ShouldNotContain("ValueParameter {");
        Regex.Matches(generated, @"(\w+) \?\? throw").Select(static match => match.Groups[1].Value)
            .ShouldBe(["SizeParameter", "WatchedParameter", "FallbackParameter", "ValueParameter"]);
    }

    // The descriptor is in another part than the marked property, so editing that part has to reach the generated one.
    [Fact]
    public void AddingAndRemovingAHandwrittenDescriptor_UpdatesTheGeneratedSource()
    {
        var token = TestContext.Current.CancellationToken;
        var compilation = Create(Preamble + """
            public sealed partial record Settings : IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }
            }
            """, "namespace Consumer; public sealed partial record Settings;");
        var edited = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Last(), CSharpSyntaxTree.ParseText("""
            using HEAL.HeuristicLib;

            namespace Consumer;

            public sealed partial record Settings
            {
                public static Parameter<Settings, double> RateParameter { get; } =
                    new(nameof(Rate), static settings => settings.Rate,
                        static (settings, value) => settings with { Rate = value });
            }
            """, ParseOptions, cancellationToken: token));

        var driver = Driver().RunGenerators(compilation, token);
        var original = Generated(driver);
        driver = driver.RunGenerators(edited, token);
        var changed = Generated(driver);
        driver = driver.RunGenerators(compilation, token);

        original.ShouldContain("RateParameter {");
        changed.ShouldNotContain("RateParameter {");
        Generated(driver).ShouldBe(original);

        static string Generated(GeneratorDriver driver) =>
            driver.GetRunResult().GeneratedTrees.Select(static tree => tree.ToString()).Single(static text => text.Contains("RateParameter"));
    }

    // The page on declaring parameters shows this output with short type names.
    [Fact]
    public void TheDocumentedDeclarations_AreTheGeneratedOnes()
    {
        var examples = Path.Combine(SourceCompilation.FindRepositoryRoot(), "test", "HeuristicLib.Tests.Docs", "Configuration");
        var example = Path.Combine(examples, "AuthoringDocumentationSpecs.cs");
        var documented = Region(Path.Combine(examples, "AuthoringHandwrittenDeclarations.cs"), "nudge-handwritten-declarations");

        var output = ShouldGenerateCleanly(Create(Region(example, "nudge-imports") + "namespace Consumer;\n" + Region(example, "nudge-mutator")));

        var generated = output.SyntaxTrees.Select(static tree => tree.ToString()).Single(static text => text.Contains("StepParameter"));
        var shortened = Regex.Replace(generated, @"global::(\w+\.)+|@", "").ReplaceLineEndings("\n");
        shortened.ShouldEndWith(documented);
    }

    private static string Region(string path, string name)
    {
        var text = File.ReadAllText(path).ReplaceLineEndings("\n");
        var start = text.IndexOf($"#region {name}\n", StringComparison.Ordinal) + $"#region {name}\n".Length;
        return text[start..text.IndexOf($"#endregion {name}\n", StringComparison.Ordinal)];
    }

    // The compilation declares no converter for any of these types, so generation depends only on the declared types.
    [Fact]
    public void OrdinaryDataTypes_AreAcceptedWithoutConverters()
    {
        ShouldGenerateCleanly("""
            public readonly record struct Waypoint(double X, double Y);

            public sealed class Route
            {
                public double Length { get; init; }
            }

            // A derived record could also be a configuration, but the declared type is data.
            public record Profile(string Name);

            public abstract record Branch : IConfigurationNode;

            public sealed partial record Settings : IConfigurationNode
            {
                [Parameter]
                public Waypoint Target { get; init; }

                [Parameter]
                public Waypoint? Detour { get; init; }

                [Parameter]
                public required Route Itinerary { get; init; }

                [Parameter]
                public required Profile Driver { get; init; }

                [Parameter]
                public required RealVector Origin { get; init; }

                [Parameter]
                public TimeSpan Budget { get; init; }

                [Parameter]
                public ValueArray<Waypoint> Stops { get; init; }

                [Parameter]
                public required IOperator<Mutation, RealVector> Mutator { get; init; }

                [Parameter]
                public required Branch Trunk { get; init; }
            }

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared(Settings settings)
                {
                    Parameter<Settings, Waypoint> target = Settings.TargetParameter;
                    Parameter<Settings, Waypoint?> detour = Settings.DetourParameter;
                    Parameter<Settings, Route> itinerary = Settings.ItineraryParameter;
                    Parameter<Settings, Profile> driver = Settings.DriverParameter;
                    Parameter<Settings, RealVector> origin = Settings.OriginParameter;
                    Parameter<Settings, TimeSpan> budget = Settings.BudgetParameter;
                    Parameter<Settings, ValueArray<Waypoint>> stops = Settings.StopsParameter;
                    Parameter<Settings, IOperator<Mutation, RealVector>> mutator = Settings.MutatorParameter;
                    Parameter<Settings, Branch> trunk = Settings.TrunkParameter;
                    return [target, detour, itinerary, driver, origin, budget, stops, mutator, trunk,
                        .. Settings.Parameters, .. settings.GetParameters()];
                }
            }
            """);
    }

    // A Parameter reports the delegate to a substitution, which cannot reach the configurations that the delegate creates.
    [Fact]
    public void DelegateTypes_BecomeParameters()
    {
        ShouldGenerateCleanly("""
            public delegate double Score(double value);

            public sealed partial record Settings<TCandidate> : IConfigurationNode
            {
                [Parameter]
                public required Func<TCandidate, IOperator<Mutation, TCandidate>> Build { get; init; }

                [Parameter]
                public Action<string>? Log { get; init; }

                [Parameter]
                public required Score Rating { get; init; }

                [Parameter]
                public required Delegate Callback { get; init; }
            }

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared<TCandidate>(Settings<TCandidate> settings)
                {
                    Parameter<Settings<TCandidate>, Func<TCandidate, IOperator<Mutation, TCandidate>>> build =
                        Settings<TCandidate>.BuildParameter;
                    Parameter<Settings<TCandidate>, Action<string>?> log = Settings<TCandidate>.LogParameter;
                    Parameter<Settings<TCandidate>, Score> rating = Settings<TCandidate>.RatingParameter;
                    Parameter<Settings<TCandidate>, Delegate> callback = Settings<TCandidate>.CallbackParameter;
                    return [build, log, rating, callback, .. Settings<TCandidate>.Parameters, .. settings.GetParameters()];
                }
            }
            """);
    }

    [Fact]
    public void RecursivelyConstructedCollection_StopsAfterCheckingItsElementDeclaration()
    {
        ShouldGenerateCleanly("""
            public sealed class Chain<T> : List<Chain<T[]>> { }

            public sealed partial record Settings : IConfigurationNode
            {
                [Parameter]
                public required Chain<int> Values { get; init; }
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
                    Parameter<Repeat<TCandidate>, int> rounds = Repeat<TCandidate>.RoundsParameter;
                    Parameter<Repeat<TCandidate>, IOperator<Selection, TCandidate>> selector =
                        Repeat<TCandidate>.SelectorParameter;
                    return [rounds, selector, .. Repeat<TCandidate>.Parameters, .. repeat.GetParameters()];
                }
            }
            """);
    }

    [Theory]
    [InlineData("Consumer.Tagged`1", "TournamentSelector")] // library base in another assembly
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
                    Parameter<Tagged<int>, string> label = Tagged<int>.LabelParameter;
                    Parameter<Scaled, double> factor = Scaled.FactorParameter;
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

    // The generator names one file per record. A name it cannot use would leave the whole project without parameters.
    [Fact]
    public void UnusualRecordNames_GetDistinctFiles()
    {
        // A keyword needs an escape, U+203F may occur in an identifier but in no file name, and the last two differ only in case.
        ShouldGenerateCleanly(Create("""
            using System.Collections.Generic;
            using HEAL.HeuristicLib;

            namespace @class;

            public sealed partial record Tied\u203FName : IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }
            }

            public sealed partial record Limit : IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }
            }

            public sealed partial record LIMIT : IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }
            }

            file static class Usage
            {
                public static IReadOnlyList<IParameter> Declared { get; } =
                    [Tied\u203FName.RateParameter, Limit.RateParameter, LIMIT.RateParameter];
            }
            """));
    }

    // Listing the interface again maps it to the generated override, which the base's explicit implementation would hide.
    [Fact]
    public void ReimplementedInterface_ReachesTheGeneratedOverride()
    {
        var output = ShouldGenerateCleanly(ExplicitBase + """
            public sealed partial record Settings : Explicit, IConfigurationNode
            {
                [Parameter]
                public double Rate { get; init; }
            }
            """);

        var settings = output.GetTypeByMetadataName("Consumer.Settings").ShouldNotBeNull();
        var contract = settings.AllInterfaces.Single(static type => type.Name == nameof(IConfigurationNode))
            .GetMembers("GetParameters").ShouldHaveSingleItem();
        settings.FindImplementationForInterfaceMember(contract).ShouldNotBeNull().ContainingType.Name.ShouldBe("Settings");
    }

    [Fact]
    public void RecordsWithoutMarkedProperties_StayAsDeclared()
    {
        var output = ShouldGenerateCleanly("""
            [Configuration("Consumer.Manual")]
            public sealed record Manual : IConfigurationNode
            {
                public int Size { get; init; }

                public static Parameter<Manual, int> SizeParameter { get; } =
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
            using HEAL.HeuristicLib;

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
                    Parameter<Settings, double> rate = Settings.RateParameter;
                    Parameter<Settings, int> limit = Settings.LimitParameter;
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
            using HEAL.HeuristicLib;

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
                    Parameter<Library.Sized, int> size = Library.Sized.SizeParameter;
                    Parameter<Scaled, double> factor = Scaled.FactorParameter;
                    return [size, factor, .. Scaled.Parameters, .. scaled.GetParameters()];
                }
            }
            """, MetadataReference.CreateFromImage(image.ToArray()));
    }

    [Fact]
    public void DocumentationWarnings_CoverConsumerMembersButNotGeneratedOnes()
    {
        var token = TestContext.Current.CancellationToken;
        var parseOptions = ParseOptions.WithDocumentationMode(DocumentationMode.Diagnose);
        var source = CSharpSyntaxTree.ParseText("""
            using HEAL.HeuristicLib;

            namespace Consumer;

            /// <summary>A documented configuration.</summary>
            public partial record Settings : IConfigurationNode
            {
                /// <summary>A documented setting.</summary>
                [Parameter]
                public double Rate { get; init; }

                public double Half => Rate / 2;
            }
            """, parseOptions, cancellationToken: token);
        var compilation = CSharpCompilation.Create(Consumer, [source], References, CompilationOptions);

        Driver(parseOptions: parseOptions).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, token);

        diagnostics.ShouldBeEmpty();
        output.GetTypeByMetadataName("Consumer.Settings")!.GetMembers("RateParameter").ShouldHaveSingleItem();
        var warning = output.GetDiagnostics(token)
            .Where(static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning && diagnostic.Location.IsInSource)
            .ShouldHaveSingleItem();
        warning.Id.ShouldBe("CS1591");
        warning.GetMessage().ShouldContain("Settings.Half");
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
    [InlineData(InvalidShape.HiddenBaseProperty, "TournamentSize")]
    [InlineData(InvalidShape.PrivateDescriptor, "RateParameter")]
    [InlineData(InvalidShape.ForeignDescriptor, "TournamentSizeParameter")]
    [InlineData(InvalidShape.UnlistedDescriptor, "SpeedParameter")]
    [InlineData(InvalidShape.PrivateGetter, "RateParameter")]
    [InlineData(InvalidShape.UnlistedField, "SpeedParameter")]
    [InlineData(InvalidShape.UnlistedForeignDescriptor, "SpeedParameter")]
    [InlineData(InvalidShape.NullableNumber, "'int', which cannot hold null")]
    [InlineData(InvalidShape.NullabilityBesideDescriptor, "set IsNullable of 'Label' on 'LabelParameter'")]
    [InlineData(InvalidShape.DataBesideDescriptor, "set IsData of 'Label' on 'LabelParameter'")]
    [InlineData(InvalidShape.SpanProperty, "unsupported parameter type 'System.ReadOnlySpan<int>'")]
    [InlineData(InvalidShape.ManualGetParameters, "GetParameters")]
    [InlineData(InvalidShape.ExplicitBaseGetParameters, "GetParameters")]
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

    // Each type could hold a configuration that a setting would hide from walks, so the author has to say that it is data
    // or declare it by hand. The fragment names what the report explains.
    [Theory]
    [InlineData("IReadOnlyList<Leaf>", "configurations of type 'Consumer.Leaf'")] // a configuration list behind an interface
    [InlineData("ValueArray<IConfigurationNode>", "configurations of type 'HEAL.HeuristicLib.IConfigurationNode'")]
    [InlineData("ValueArray<Leaf?>", "configurations of type 'Consumer.Leaf")] // a walk needs every element
    [InlineData("ValueArray<Pebble>", "configurations of type 'Consumer.Pebble'")] // no list of structs is a list of nodes
    [InlineData("ValueArray<Leaf>?", "configurations of type 'Consumer.Leaf'")]
    [InlineData("Leaf[]", "configurations of type 'Consumer.Leaf'")]
    [InlineData("Dictionary<string, Leaf>", "configurations of type 'Consumer.Leaf'")]
    [InlineData("ValueArray<Func<double>>", "delegate type 'System.Func<double>' in")]
    [InlineData("TValue", "type parameter 'TValue'")]
    [InlineData("ValueArray<TValue>", "type parameter 'TValue'")]
    [InlineData("IComparable<double>", "configurations as well as data")]
    [InlineData("IReadOnlyList<double>", "configurations as well as data")] // a data list behind an interface
    [InlineData("Shape", "configurations as well as data")] // an abstract record that is no configuration
    [InlineData("object", "configurations as well as data")]
    [InlineData("System.Collections.ArrayList", "declares no element type")]
    public void TypeThatMayHoldConfigurations_ReportsHLib0009UnlessItIsMarkedAsData(string type, string concern)
    {
        var (output, diagnostics) = Generate(Source("Parameter"));

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("HLib0009");
        diagnostic.GetMessage().ShouldContain("'Value'");
        diagnostic.GetMessage().ShouldContain(concern);
        ShouldStayAsDeclared(output, "Settings");
        ShouldCompileCleanly(output);
        ShouldGenerateCleanly(Source("Parameter(IsData = true)"));

        string Source(string mark) => $$"""
            public abstract record Shape;

            public readonly record struct Pebble : IConfigurationNode;

            public sealed partial record Settings<TValue> : IConfigurationNode
            {
                [{{mark}}]
                public required {{type}} Value { get; init; }
            }
            """;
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
            InvalidShape.PrivateDescriptor => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    private static Parameter<Settings, double> RateParameter { get; } =
                        new(nameof(Rate), static settings => settings.Rate,
                            static (settings, value) => settings with { Rate = value });
                }
                """,
            InvalidShape.ForeignDescriptor => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public CountOrFraction TournamentSize { get; init; }

                    public static Parameter<TournamentSelector<RealVector>, CountOrFraction> TournamentSizeParameter => TournamentSelector<RealVector>.TournamentSizeParameter;
                }
                """,
            InvalidShape.PrivateGetter => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    public static Parameter<Settings, double> RateParameter { private get; set; } =
                        new(nameof(Rate), static settings => settings.Rate,
                            static (settings, value) => settings with { Rate = value });
                }
                """,
            InvalidShape.UnlistedField => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    public static readonly Parameter<Settings, double> SpeedParameter =
                        new(nameof(Rate), static settings => settings.Rate,
                            static (settings, value) => settings with { Rate = value });
                }
                """,
            InvalidShape.UnlistedForeignDescriptor => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    public static Parameter<GaussianMutator, double> SpeedParameter => GaussianMutator.MutationStrengthParameter;
                }
                """,
            InvalidShape.NullableNumber => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter(IsNullable = true)]
                    public int Size { get; init; }
                }
                """,
            InvalidShape.SpanProperty => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter(IsData = true)]
                    public ReadOnlySpan<int> Window { get => []; init { } }
                }
                """,
            InvalidShape.DataBesideDescriptor => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter(IsData = true)]
                    public string Label { get; init; } = "";

                    public static Parameter<Settings, string> LabelParameter { get; } =
                        new(nameof(Label), static settings => settings.Label,
                            static (settings, value) => settings with { Label = value });
                }
                """,
            InvalidShape.NullabilityBesideDescriptor => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter(IsNullable = true)]
                    public string Label { get; init; } = "";

                    public static Parameter<Settings, string> LabelParameter { get; } =
                        new(nameof(Label), static settings => settings.Label,
                            static (settings, value) => settings with { Label = value });
                }
                """,
            InvalidShape.UnlistedDescriptor => """
                public sealed partial record Settings : IConfigurationNode
                {
                    [Parameter]
                    public double Rate { get; init; }

                    public static Parameter<Settings, double> SpeedParameter { get; } =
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
            InvalidShape.ExplicitBaseGetParameters => ExplicitBase + """
                public sealed partial record Settings : Explicit
                {
                    [Parameter]
                    public double Rate { get; init; }
                }
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null)
        };
    }

    public enum InvalidShape
    {
        UnmarkedInitProperty,
        NotPartial,
        HiddenBaseProperty,
        PrivateDescriptor,
        ForeignDescriptor,
        UnlistedDescriptor,
        PrivateGetter,
        UnlistedField,
        UnlistedForeignDescriptor,
        NullableNumber,
        NullabilityBesideDescriptor,
        DataBesideDescriptor,
        SpanProperty,
        ManualGetParameters,
        ExplicitBaseGetParameters
    }

    private static CSharpCompilation Create(params string[] sources)
    {
        return CSharpCompilation.Create(
            Consumer, sources.Select(static source => CSharpSyntaxTree.ParseText(source, ParseOptions)), References,
            CompilationOptions);
    }

    private static GeneratorDriver Driver(bool trackSteps = false, CSharpParseOptions? parseOptions = null)
    {
        return CSharpGeneratorDriver.Create(
            [new ParameterGenerator().AsSourceGenerator()], parseOptions: parseOptions ?? ParseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackSteps));
    }

    private static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics) Run(Compilation compilation)
    {
        Driver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, diagnostics);
    }

    private static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics) Generate(string source)
    {
        return Run(Create(Preamble + source));
    }

    private static Compilation ShouldGenerateCleanly(string source, params MetadataReference[] friends)
    {
        return ShouldGenerateCleanly(Create(Preamble + source).AddReferences(friends));
    }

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
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error
                || (diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Location.IsInSource))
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
