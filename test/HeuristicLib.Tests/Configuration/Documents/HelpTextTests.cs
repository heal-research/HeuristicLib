using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Analyzers.Generators;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Tests.Configuration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

[assembly: ConfigurationHelp(typeof(HelpTextTests.Handwritten<>), "Written by hand.")]
[assembly: ConfigurationHelp(typeof(HelpTextTests.Handwritten<int>), "Size", "How many.")]

namespace HEAL.HeuristicLib.Tests.Configuration;

// Help texts from the XML summaries of a consumer, whose assembly is compiled with the generators, up to the description.
public sealed class HelpTextTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using HEAL.HeuristicLib;
        using HEAL.HeuristicLib.Configuration;

        [assembly: ConfigurationHelp(typeof(Probe.Chosen<>), "By hand.")]

        namespace Probe;

        public enum Mode { Fast, Exact }

        public interface ITagged
        {
            /// <summary>Gets the tag of the contract.</summary>
            string Tag { get; }
        }

        /// <summary>A base without an identifier.</summary>
        public abstract partial record Limited : IConfigurationNode
        {
            /// <summary>Gets the limit, or <see langword="null"/> for none.</summary>
            [Parameter]
            public int? Limit { get; init; }
        }

        /// <summary>
        /// Scales by <see cref="Rate"/> up to <see cref="Limited.Limit"/>, unlike <see cref="Stepped"/> with its
        /// <see cref="Stepped.Delta"/>, <see cref="Mode.Fast"/> or <c>x + 1</c>.
        /// <para>Uses <see cref="Math.Sqrt(double)"/> and <see cref="Mode">another mode</see>.</para>
        /// </summary>
        /// <remarks>Never shown.</remarks>
        [Configuration("Probe.Scaled")]
        public sealed partial record Scaled : Limited, ITagged
        {
            /// <summary>Gets or sets the "rate" \ share, 1 &lt; 2.</summary>
            [Parameter]
            public double Rate { get; init; }

            /// <inheritdoc cref="Stepped.Delta"/>
            [Parameter]
            public double Step { get; init; }

            /// <inheritdoc/>
            [Parameter]
            public string Tag { get; init; } = "";

            [Parameter]
            public int Silent { get; init; }
        }

        /// <summary>Moves by <paramref name="Delta"/>.</summary>
        /// <param name="Delta">Gets the step.</param>
        /// <param name="Count">Gets the number of steps.</param>
        [Configuration("Probe.Stepped")]
        public sealed partial record Stepped([property: Parameter] double Delta, int Count = 1) : IConfigurationNode
        {
            [Parameter]
            public int Count { get; init; } = Count;
        }

        public interface IKind { }
        [ConfigurationOption("Plain")] public sealed class Plain : IKind { }

        /// <summary>Chooses a kind.</summary>
        /// <typeparam name="TKind">The kind to use, not a <typeparamref name="TKind"/>.</typeparam>
        [Configuration("Probe.Chosen")]
        public sealed record Chosen<[ConfigurationChoice("Kind")] TKind> : IConfigurationNode where TKind : IKind;

        /// <summary>A base outside the library's contracts.</summary>
        public abstract record Plainer
        {
            /// <summary>Gets the weight.</summary>
            public double Weight { get; init; }
        }

        /// <summary>Gets along with <see cref="ITagged.Tag"/>, <see cref="Tag"/> and <paramref name="distance"/>.</summary>
        [Configuration("Probe.Mapped")]
        public sealed record Mapped : Plainer, IConfigurationNode, ITagged
        {
            internal Mapped(double distance, string tag) { Step = distance; Tag = tag; }

            public Mapped([ConfigurationArgument("Step")] double distance) { Step = distance; }

            /// <summary>Gets or sets the step.</summary>
            public double Step { get; set; }

            /// <summary>Gets the tag.</summary>
            public string Tag { get; init; } = "";

            /// <summary>Gets a value that is computed.</summary>
            public double Twice => 2 * Step;

            public static IReadOnlyList<IParameter> Parameters { get; } =
            [
                new Parameter<Mapped, double>(nameof(Step), static node => node.Step, static (node, value) => node with { Step = value }),
                new Parameter<Mapped, string>(nameof(Tag), static node => node.Tag, static (node, value) => node with { Tag = value }),
                new Parameter<Mapped, double>(nameof(Weight), static node => node.Weight, static (node, value) => node with { Weight = value })
            ];

            public IReadOnlyList<IParameter> GetParameters() => Parameters;
        }

        /// <summary>Waits for <paramref name="delay"/>.</summary>
        [Configuration("Probe.Constructed")]
        public sealed class Constructed(int delay, [ConfigurationArgument("Limit")] int maximum) : IConfigurationNode
        {
            /// <summary>Gets the delay.</summary>
            public int Delay { get; } = delay;

            /// <summary>Gets the longest delay.</summary>
            public int Limit { get; } = maximum;

            /// <summary>Gets a value that is computed.</summary>
            public int Twice => 2 * Delay;

            public static IReadOnlyList<IParameter> Parameters { get; } =
            [
                new Parameter<Constructed, int>(nameof(Delay), static node => node.Delay, static (node, value) => new(value, node.Limit)),
                new Parameter<Constructed, int>(nameof(Limit), static node => node.Limit, static (node, value) => new(node.Delay, value))
            ];

            public IReadOnlyList<IParameter> GetParameters() => Parameters;
        }

        /// <summary>Covers <paramref name="size"/>.</summary>
        [Configuration("Probe.Shielded")]
        public sealed partial record Shielded : IConfigurationNode
        {
            public Shielded([ConfigurationArgument("Width")] int size) { Width = size; }

            // A catalog calls only public constructors.
            private Shielded([ConfigurationArgument("Height")] int size, Action label) { Width = size; }

            [Parameter]
            public int Width { get; init; }
        }

        /// <summary>Covers <paramref name="size"/> and <paramref name="start"/>.</summary>
        [Configuration("Probe.Overloaded")]
        public sealed partial record Overloaded : IConfigurationNode
        {
            public Overloaded(Action label, [ConfigurationArgument("Height")] int size, [ConfigurationArgument("Height")] int start) { Height = size + start; }

            public Overloaded([ConfigurationArgument("Width")] int size) { Width = size; }

            /// <summary>Gets the width.</summary>
            [Parameter]
            public int Width { get; init; }

            /// <summary>Gets the height.</summary>
            [Parameter]
            public int Height { get; init; }
        }

        /// <summary>Grows from <c></c> a root.</summary>
        public abstract partial record Root : IConfigurationNode
        {
            /// <summary>Gets the depth.</summary>
            [Parameter]
            public virtual int Depth { get; init; }
        }

        public abstract record Undocumented : Root
        {
            public override int Depth { get; init; }
        }

        /// <inheritdoc cref="Stepped" path="/remarks"/>
        /// <inheritdoc path="/summary"/>
        [Configuration("Probe.Leaf")]
        public sealed partial record Leaf : Undocumented
        {
            /// <inheritdoc cref="Undocumented.Depth"/>
            [Parameter]
            public int Width { get; init; }

            /// <inheritdoc cref="Root.Depth" path="/remarks"/>
            [Parameter]
            public int Height { get; init; }
        }

        /// <summary>Not exposed.</summary>
        internal sealed record Hidden : IConfigurationNode;
        """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview, DocumentationMode.Diagnose);
    private static readonly Lazy<Assembly> Probe = new(() => Load(Generate(Create(ParseOptions, Source))));
    private static readonly ConfigurationCatalog Core = ConfigurationCatalog.Discover(typeof(ConfigurationCatalog).Assembly);

    [Theory]
    [InlineData("Probe.Scaled", null, "Scales by `Rate` up to `Limit`, unlike `Stepped` with its `Stepped.Delta`, `Fast` or `x + 1`. Uses `Math.Sqrt` and another mode.")]
    [InlineData("Probe.Scaled", "Rate", "The \"rate\" \\ share, 1 < 2.")]
    [InlineData("Probe.Scaled", "Step", "The step.")]
    [InlineData("Probe.Scaled", "Tag", "The tag of the contract.")]
    [InlineData("Probe.Scaled", "Limit", "The limit, or `null` for none.")]
    [InlineData("Probe.Scaled", "Silent", null)]
    [InlineData("Probe.Stepped", null, "Moves by `Delta`.")]
    [InlineData("Probe.Stepped", "Delta", "The step.")]
    [InlineData("Probe.Stepped", "Count", "The number of steps.")]
    [InlineData("Probe.Chosen", null, "By hand.")]
    [InlineData("Probe.Chosen", "Kind", "The kind to use, not a `Kind`.")]
    [InlineData("Probe.Overloaded", null, "Covers `size` and `Height`.")]
    [InlineData("Probe.Shielded", null, "Covers `Width`.")]
    [InlineData("Probe.Mapped", null, "Gets along with `Tag`, `Tag` and `Step`.")]
    [InlineData("Probe.Mapped", "Step", "The step.")]
    [InlineData("Probe.Mapped", "Tag", "The tag.")]
    [InlineData("Probe.Mapped", "Weight", "The weight.")]
    [InlineData("Probe.Leaf", null, "Grows from a root.")]
    [InlineData("Probe.Leaf", "Width", "The depth.")]
    [InlineData("Probe.Leaf", "Height", null)]
    [InlineData("Probe.Constructed", null, "Waits for `Delay`.")]
    [InlineData("Probe.Constructed", "Delay", "The delay.")]
    [InlineData("Probe.Constructed", "Limit", "The longest delay.")]
    public void ASummaryBecomesPlainTextThatNamesSettingsByTheirKeys(string id, string? key, string? expected)
    {
        var description = ConfigurationCatalog.Discover(Probe.Value).Describe(id);

        (key is null ? description.Description : description.Parameters[key].Description).ShouldBe(expected);
    }

    [Fact]
    public void OnlyPublicConfigurationsAreDeclared()
    {
        var declared = Probe.Value.GetCustomAttributes<ConfigurationHelpAttribute>().Select(help => (help.Type.Name, help.ParameterName)).ToArray();

        // A base has no entry of its own, so only its settings are declared.
        declared.ShouldBe<(string, string?)>(
            [("Limited", "Limit"), ("Scaled", null), ("Scaled", "Rate"), ("Scaled", "Step"), ("Scaled", "Tag"), ("Stepped", null), ("Stepped", "Delta"), ("Stepped", "Count"), ("Chosen`1", null), ("Chosen`1", "Kind"),
                ("Shielded", null), ("Overloaded", null), ("Overloaded", "Width"), ("Overloaded", "Height"), ("Mapped", null), ("Mapped", "Step"), ("Mapped", "Tag"), ("Mapped", "Weight"),
                ("Root", "Depth"), ("Leaf", null), ("Leaf", "Width"),
                ("Constructed", null), ("Constructed", "Delay"), ("Constructed", "Limit")],
            ignoreOrder: true);
    }

    // The compiler only reads documentation comments when the project generates a documentation file.
    [Fact]
    public void WithoutDocumentationNothingIsDeclared()
    {
        var output = Generate(Create(ParseOptions.WithDocumentationMode(DocumentationMode.None), Source));

        output.SyntaxTrees.ShouldNotContain(tree => tree.FilePath.EndsWith("ConfigurationHelp.g.cs"));
    }

    [Fact]
    public void AnUnrelatedEditReusesTheOutput()
    {
        var compilation = Create(ParseOptions, Source, "class Unrelated { }");
        var driver = CSharpGeneratorDriver.Create([new HelpTextGenerator().AsSourceGenerator()], parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true)).RunGenerators(compilation, TestContext.Current.CancellationToken);
        var edited = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Last(), CSharpSyntaxTree.ParseText("class Edited { }", ParseOptions, cancellationToken: TestContext.Current.CancellationToken));

        var result = driver.RunGenerators(edited, TestContext.Current.CancellationToken).GetRunResult().Results.ShouldHaveSingleItem();

        result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(step => step.Outputs)
            .ShouldAllBe(output => output.Reason == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void AnObsoleteOrExperimentalConfigurationCausesNoDiagnosticInTheGeneratedCode()
    {
        const string source = """
            using HEAL.HeuristicLib;
            using HEAL.HeuristicLib.Configuration;

            /// <summary>Replaced.</summary>
            [System.Obsolete("Use another.")]
            [Configuration("Probe.Old")]
            public sealed record Old : IConfigurationNode;

            /// <summary>On trial.</summary>
            [System.Diagnostics.CodeAnalysis.Experimental("PROBE001")]
            [Configuration("Probe.Trial")]
            public sealed record Trial : IConfigurationNode;

            /// <summary>Removed.</summary>
            [System.Obsolete("Use another.", true)]
            [Configuration("Probe.Removed")]
            public sealed record Removed : IConfigurationNode;

            /// <summary>A removed group.</summary>
            [System.Obsolete("Use another.", error: true)]
            public static class Group
            {
                /// <summary>Removed with its group.</summary>
                [Configuration("Probe.Member")]
                public sealed record Member : IConfigurationNode;
            }
            """;

        var output = Generate(Create(ParseOptions, source));

        output.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).ShouldBeEmpty();
        var catalog = ConfigurationCatalog.Discover(Load(output));
        catalog.Describe("Probe.Trial").Description.ShouldBe("On trial.");
        // No code can name these types, so they have no text.
        catalog.Describe("Probe.Removed").Description.ShouldBeNull();
        catalog.Describe("Probe.Member").Description.ShouldBeNull();
    }

    [Fact]
    public void AHandwrittenDeclarationNeedsNoGenerator()
    {
        var description = ConfigurationCatalog.Discover(typeof(HelpTextTests).Assembly).Describe("Help.Handwritten");

        description.Description.ShouldBe("Written by hand.");
        description.Parameters["Size"].Description.ShouldBe("How many.");
        description.Parameters["Other"].Description.ShouldBeNull();
        var json = JsonNode.Parse(description.ToJson())!;
        json["description"]!.GetValue<string>().ShouldBe("Written by hand.");
        json["parameters"]!.AsArray().Select(input => input!["description"]?.GetValue<string>()).ShouldBe(["How many.", null]);
    }

    [Fact]
    public void AProjectBuiltWithTheGeneratorCarriesItsTexts()
    {
        ConfigurationCatalog.Discover(typeof(Consumer.IScaling).Assembly).Describe("Consumer.ScaledOffset").Description
            .ShouldBe("A consumer's adaptation whose scaling a document selects by name.");
    }

    [Fact]
    public void EveryCoreEntryAndInputHasAText()
    {
        var descriptions = Core.Types.Keys.Select(Core.Describe).ToArray();

        descriptions.Where(description => string.IsNullOrWhiteSpace(description.Description)).Select(description => description.Id).ShouldBeEmpty();
        descriptions.SelectMany(description => description.Parameters.Values.Where(input => string.IsNullOrWhiteSpace(input.Description))
            .Select(input => $"{description.Id}.{input.Name}")).ShouldBeEmpty();
    }

    // A binding keeps the texts, also those of an inherited input and of one that reuses another configuration's text.
    [Fact]
    public void ABoundDescriptionKeepsTheTexts()
    {
        var bound = Core.Describe("NSGA2").Bind<IAlgorithm<HEAL.HeuristicLib.RealVectors.RealVector>>();

        bound.IsBound.ShouldBeTrue();
        bound.Description.ShouldBe(Core.Describe("NSGA2").Description);
        bound.Parameters["Mutator"].Description.ShouldBe("Mutates offspring, each with the probability `MutationRate`.");
        bound.Parameters["Interceptor"].Description!.ShouldEndWith("or `null` to leave the states unchanged.");
    }

    private static CSharpCompilation Create(CSharpParseOptions options, params string[] sources)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(IConfigurationNode).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        return CSharpCompilation.Create("HelpTextProbe", sources.Select(source => CSharpSyntaxTree.ParseText(source, options)), references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    private static Compilation Generate(CSharpCompilation compilation)
    {
        CSharpGeneratorDriver.Create([new ParameterGenerator().AsSourceGenerator(), new HelpTextGenerator().AsSourceGenerator()],
                parseOptions: (CSharpParseOptions)compilation.SyntaxTrees[0].Options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        diagnostics.ShouldBeEmpty();
        return output;
    }

    private static Assembly Load(Compilation compilation)
    {
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        result.Success.ShouldBeTrue(string.Join(Environment.NewLine, result.Diagnostics));
        image.Position = 0;
        return new AssemblyLoadContext(compilation.AssemblyName).LoadFromStream(image);
    }

    [Configuration("Help.Handwritten")]
    public sealed record Handwritten<T> : IConfigurationNode
    {
        public int Size { get; init; }

        public int Other { get; init; }

        public static Parameter<Handwritten<T>, int> SizeParameter { get; } =
            new(nameof(Size), static node => node.Size, static (node, value) => node with { Size = value });

        public static Parameter<Handwritten<T>, int> OtherParameter { get; } =
            new(nameof(Other), static node => node.Other, static (node, value) => node with { Other = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [SizeParameter, OtherParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }
}
