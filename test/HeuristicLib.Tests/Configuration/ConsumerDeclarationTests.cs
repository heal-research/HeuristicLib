using System.Reflection;
using System.Runtime.Loader;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Tests.TestSupport;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Declarations that a consumer's assembly can get wrong, each compiled into an assembly of its own.
public sealed class ConsumerDeclarationTests
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using HEAL.HeuristicLib.Configuration;
        using HEAL.HeuristicLib.Encodings.RealVectors;
        using HEAL.HeuristicLib.Execution;
        namespace Probe;
        """;

    // A generic owner whose candidate comes from its slot, and whose tag is chosen by name.
    private static readonly Lazy<Assembly> Tags = new(() => Compile("""
        public interface IProbe<T> : IConfigurationNode { }
        public interface ITag<T> { }
        [ConfigurationOption("Plain")] public sealed class Plain<T> : ITag<T> { }
        [ConfigurationOption("Numbered")] public sealed class Numbered : ITag<int> { }
        // Fits only integer candidates, where nothing determines its own argument.
        [ConfigurationOption("Spare")] public sealed class Spare<TExtra> : ITag<int> { }
        [Configuration("Probe.Tagged")] public sealed class Tagged<T, [ConfigurationChoice("Tag")] TTag> : IProbe<T> where TTag : ITag<T> { }
        """));

    // The other declarations of an owner with a choice: a child that supplies an argument, and a member whose parameter has another name.
    private static readonly Lazy<Assembly> Owners = new(() => Compile("""
        public interface IProbe<T> : IConfigurationNode { }
        public interface IPair<TFirst, TSecond> : IConfigurationNode { }
        public interface ITag<T> { }
        [ConfigurationOption("Plain")] public sealed class Plain<T> : ITag<T> { }
        [ConfigurationOption("Numbered")] public sealed class Numbered : ITag<int> { }
        [Configuration("Probe.Texts")] public sealed record Texts : IPair<string, double> { }
        [Configuration("Probe.Measured")] public sealed record Measured<T> : IPair<T, double> { }

        [Configuration("Probe.Paired")]
        public sealed record Paired<T, TOther, [ConfigurationChoice("Tag")] TTag>(IPair<T, TOther> Child) : IProbe<T> where TTag : ITag<T>
        {
            public static Parameter<Paired<T, TOther, TTag>, IPair<T, TOther>> ChildParameter { get; } =
                new(nameof(Child), static node => node.Child, static (node, value) => node with { Child = value });
            public static IReadOnlyList<IParameter> Parameters { get; } = [ChildParameter];
            public IReadOnlyList<IParameter> GetParameters() => Parameters;
        }

        // A text candidate violates the constraints of the owner and of its slot, but the owner stays open without its child.
        public interface IWidth<T> : IConfigurationNode where T : struct { }
        [Configuration("Probe.Wide")] public sealed record Wide : IWidth<int> { }
        [Configuration("Probe.Limited")]
        public sealed record Limited<T, TOther>(IWidth<T> Width, IPair<T, TOther>? Child = null) : IProbe<T> where T : struct
        {
            public static Parameter<Limited<T, TOther>, IWidth<T>> WidthParameter { get; } =
                new(nameof(Width), static node => node.Width, static (node, value) => node with { Width = value });
            public static Parameter<Limited<T, TOther>, IPair<T, TOther>?> ChildParameter { get; } =
                new(nameof(Child), static node => node.Child, static (node, value) => node with { Child = value });
            public static IReadOnlyList<IParameter> Parameters { get; } = [WidthParameter, ChildParameter];
            public IReadOnlyList<IParameter> GetParameters() => Parameters;
        }

        [Configuration("Probe.Renamed")]
        public sealed record Renamed<T, [ConfigurationChoice("Tag")] TTag> : IProbe<T> where TTag : ITag<T>
        {
            public int Width { get; init; }
            public static Parameter<Renamed<T, TTag>, int> SizeParameter { get; } =
                new(nameof(Width), static node => node.Width, static (node, value) => node with { Width = value });
            public static IReadOnlyList<IParameter> Parameters { get; } = [SizeParameter];
            public IReadOnlyList<IParameter> GetParameters() => Parameters;
        }
        """));

    private static readonly Lazy<Assembly> Invalid = new(() => Compile("""
        public interface IProbe<T> : IConfigurationNode { }
        public interface IMode { }
        [ConfigurationOption("Fast")] public sealed class Fast : IMode { }
        [ConfigurationOption("Fast")] public sealed class Quick : IMode { }
        [ConfigurationOption("Slow")] public sealed class Slow : IMode { }
        [Configuration("Probe.Moded")] public sealed class Moded<[ConfigurationChoice("Mode")] TMode> : IConfigurationNode where TMode : IMode { }

        // The constraint cannot determine TExtra, whatever the candidate.
        public interface ILabel<T> { }
        [ConfigurationOption("Loose")] public sealed class Loose<T, TExtra> : ILabel<T> { }
        [Configuration("Probe.Labeled")] public sealed class Labeled<T, [ConfigurationChoice("Label")] TLabel> : IProbe<T> where TLabel : ILabel<T> { }

        // The choice name is already a declared setting.
        [Configuration("Probe.Named")]
        public sealed record Named<[ConfigurationChoice("Label")] TMode>(string Label) : IConfigurationNode where TMode : IMode
        {
            public static Parameter<Named<TMode>, string> LabelParameter { get; } =
                new(nameof(Label), static node => node.Label, static (node, value) => node with { Label = value });
            public static IReadOnlyList<IParameter> Parameters { get; } = [LabelParameter];
            public IReadOnlyList<IParameter> GetParameters() => Parameters;
        }

        // A declared setting already determines the chosen argument.
        [Configuration("Probe.Echo")]
        public sealed record Echo<[ConfigurationChoice("Mode")] TMode>(TMode Sample) : IConfigurationNode where TMode : IMode
        {
            public static Parameter<Echo<TMode>, TMode> SampleParameter { get; } =
                new(nameof(Sample), static node => node.Sample, static (node, value) => node with { Sample = value });
            public static IReadOnlyList<IParameter> Parameters { get; } = [SampleParameter];
            public IReadOnlyList<IParameter> GetParameters() => Parameters;
        }
        """));

    [Fact]
    public void AGenericOptionClosesFromTheOwnersOtherArguments()
    {
        var catalog = ConfigurationCatalog.Discover(Tags.Value);
        var root = Tags.Value.GetType("Probe.IProbe`1")!;
        var plain = Tags.Value.GetType("Probe.Plain`1")!;

        var built = catalog.Build(Tagged("Plain"), root.MakeGenericType(typeof(int)));

        built.GetType().GetGenericArguments().ShouldBe<Type>([typeof(int), plain.MakeGenericType(typeof(int))]);
        catalog.Export(built).ShouldBe(Tagged("Plain"));
        // A closed option only fits the arguments its constraint names.
        catalog.Validate().IsValid.ShouldBeTrue();
        catalog.Describe("Probe.Tagged").Bind(root.MakeGenericType(typeof(string))).Parameters["Tag"].Choices
            .ShouldBe<string>(["Plain"]);
        catalog.Describe("Probe.Tagged").Bind(root.MakeGenericType(typeof(int))).Parameters["Tag"].Choices
            .ShouldBe<string>(["Numbered", "Plain", "Spare"]);
        catalog.CheckBuild(Tagged("Numbered"), root.MakeGenericType(typeof(string))).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "root.Tag", "expected Plain.");
    }

    [Fact]
    public void AnOptionThatTheKnownArgumentsCannotCloseIsReportedWhenSelected()
    {
        var catalog = ConfigurationCatalog.Discover(Tags.Value);
        var root = Tags.Value.GetType("Probe.IProbe`1")!.MakeGenericType(typeof(int));

        var diagnostic = catalog.CheckBuild(Tagged("Spare"), root).Diagnostics.ShouldHaveSingleItem();

        diagnostic.ShouldReport(ConfigurationCodes.IncompatibleType, "root.Tag",
            "Tag 'Spare' of 'Probe.Tagged' leaves TExtra undetermined by the constraints of TTag.");
    }

    [Fact]
    public void AGenericChildClosesFromTheOwnersKnownArgumentAndSuppliesTheOpenOne()
    {
        var catalog = ConfigurationCatalog.Discover(Owners.Value);
        var document = Paired("Plain", "Probe.Measured");

        var built = catalog.Build(document, Slot(Owners.Value, typeof(string)));

        built.GetType().GetGenericArguments().Take(2).ShouldBe<Type>([typeof(string), typeof(double)]);
        catalog.Export(built).ShouldBe(document);
    }

    [Fact]
    public void AnOwnerWithoutAnOptionForItsKnownArgumentsStillBindsItsChildren()
    {
        var catalog = ConfigurationCatalog.Discover(Owners.Value).WhereOption((name, _) => name == "Numbered");
        var slot = Slot(Owners.Value, typeof(string));

        // The child supplies TOther, so only the choice stays unresolved.
        catalog.CheckBuild(Paired("Numbered", "Probe.Texts"), slot).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnresolvedType, "root", "Cannot infer TTag for 'Probe.Paired'.");
        // The owner is described without its known argument, which would leave it without an option.
        catalog.CheckBuild(Paired("Numbered", "Probe.Measured"), slot).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnresolvedType, "root.Child", "Cannot infer T for 'Probe.Measured'.");
        catalog.FindCompatible(Paired("Numbered", "Probe.Texts"), "Child", slot)
            .Single(match => match.Description.Id == "Probe.Texts").Compatibility.ShouldBe(ConfigurationCompatibility.Conditional);
    }

    [Fact]
    public void AKnownArgumentThatAChildSlotRejectsIsReportedInsteadOfThrown()
    {
        var catalog = ConfigurationCatalog.Discover(Owners.Value);
        var slot = Slot(Owners.Value, typeof(string));
        var open = new ConfigurationDocument(new ConfigurationDefinition("Probe.Limited", [("Width", new ConfigurationDefinition("Probe.Wide"))]));

        catalog.CheckBuild(open, slot).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnresolvedType, "root", "Cannot infer TOther for 'Probe.Limited'.");
        catalog.CheckBuild(open.WithParameterValue("Child", new ConfigurationDefinition("Probe.Texts")), slot).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.IncompatibleType, "root", "'Probe.Limited' does not fit IProbe<String>. Its constraints reject String, Double.");
        // The child binds TOther through the known text argument, so the rejected owner is reported as well.
        catalog.CheckBuild(open.WithParameterValue("Child", new ConfigurationDefinition("Probe.Measured")), slot).Diagnostics
            .Select(diagnostic => diagnostic.Path).ShouldBe<string>(["root", "root.Child"]);
        catalog.FindCompatible(slot).Single(match => match.Description.Id == "Probe.Limited").Reason
            .ShouldBe(new CompatibilityReason(ConfigurationCodes.IncompatibleType, "The configuration does not accept the types inferred from the slot."));
    }

    // An open description reads the names of the members, and a closed one the names in the static list.
    [Fact]
    public void AClosedOwnerIsReadByItsListedParametersAlsoWhenItsChoiceMisfits()
    {
        var catalog = ConfigurationCatalog.Discover(Owners.Value);
        var slot = Slot(Owners.Value, typeof(int));
        var numbered = Owners.Value.GetType("Probe.Renamed`2")!.MakeGenericType(typeof(int), Owners.Value.GetType("Probe.Numbered")!);
        var document = new ConfigurationDocument(new ConfigurationDefinition("Probe.Renamed", [("Tag", "Plain"), ("Width", 3)]));

        catalog.Describe("Probe.Renamed").Parameters.Keys.ShouldBe<string>(["Size", "Tag"], ignoreOrder: true);
        catalog.CheckBuild(document, slot).Diagnostics.ShouldBeEmpty();
        catalog.Export(catalog.Build(document, slot)).ShouldBe(document);
        catalog.CheckBuild(document, numbered).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.IncompatibleType, "root.Tag", "Tag 'Plain' of 'Probe.Renamed' does not fit Renamed<Int32, Numbered>.");
    }

    [Fact]
    public void ChoiceDeclarationsThatCannotBeReadAreReportedByValidation()
    {
        var catalog = ConfigurationCatalog.Discover(Invalid.Value);

        var report = catalog.Validate();

        report.Diagnostics.ShouldAllBe(diagnostic => diagnostic.Code == ConfigurationCodes.InvalidDeclaration);
        report.Diagnostics.Select(diagnostic => diagnostic.ToString()).ShouldBe<string>(
        [
            "[\"Probe.Echo\"]: Mode: 'Probe.Echo' also determines TMode through 'Sample'.",
            "[\"Probe.Labeled\"]: Label: option Loose<T, TExtra> of 'Probe.Labeled' leaves TExtra undetermined by the constraints of TLabel.",
            "[\"Probe.Moded\"]: Mode: options Fast and Quick of 'Probe.Moded' are both called 'Fast'.",
            "[\"Probe.Named\"]: Label: duplicate parameter on 'Probe.Named'."
        ]);
        // The host resolves a collision by excluding one of the options.
        var quick = Invalid.Value.GetType("Probe.Quick")!;
        catalog.WhereOption((_, type) => type != quick).Describe("Probe.Moded").Parameters["Mode"].Choices
            .ShouldBe<string>(["Fast", "Slow"]);
    }

    [Fact]
    public void TwoConvertersForOneSettingTypeFailDiscoveryWhateverTheAssemblyOrder()
    {
        var consumer = Compile("""
            [ConfigurationConverter]
            public sealed class Coordinates : IConfigurationValueConverter<RealVector>
            {
                public ParameterShape Describe() => new ParameterShape.Text();
                public ConfigurationValue Encode(RealVector value) => string.Join(" ", value);
                public RealVector Decode(ConfigurationValue value) => throw new FormatException();
            }
            """);
        var library = typeof(GeneticAlgorithm<>).Assembly;

        var forward = Should.Throw<InvalidOperationException>(() => ConfigurationCatalog.Discover(library, consumer)).Message;
        var backward = Should.Throw<InvalidOperationException>(() => ConfigurationCatalog.Discover(consumer, library)).Message;

        backward.ShouldBe(forward);
        forward.ShouldBe($"Converters {typeof(RealVectorConverter)} and Probe.Coordinates both convert {typeof(RealVector)}.");
    }

    [Theory]
    [InlineData("public sealed class Converter(int scale) : IConfigurationValueConverter<Uri> { " + UriMembers + " }")]
    [InlineData("public abstract class Converter : IConfigurationValueConverter<Uri> { " + UriMembers + " }")]
    [InlineData("public sealed class Converter<T> : IConfigurationValueConverter<Uri> { " + UriMembers + " }")]
    [InlineData("public sealed class Converter;")]
    [InlineData("public sealed class Converter : IConfigurationValueConverter<double> { public ParameterShape Describe() => new ParameterShape.Real(); "
        + "public ConfigurationValue Encode(double value) => value; public double Decode(ConfigurationValue value) => 0; }")]
    public void AConverterDeclarationThatCannotBeRegisteredFailsDiscovery(string declaration)
    {
        var assembly = Compile("[ConfigurationConverter]\n" + declaration);

        Should.Throw<InvalidOperationException>(() => ConfigurationCatalog.Discover(assembly)).Message.ShouldContain("Probe.Converter");
    }

    private const string UriMembers = "public ParameterShape Describe() => new ParameterShape.Text(); "
        + "public ConfigurationValue Encode(Uri value) => value.ToString(); public Uri Decode(ConfigurationValue value) => new(\"x:y\");";

    private static ConfigurationDocument Tagged(string tag) => new(new ConfigurationDefinition("Probe.Tagged", [("Tag", (Value)tag)]));

    private static ConfigurationDocument Paired(string tag, string child)
    {
        return new(new ConfigurationDefinition("Probe.Paired", [("Tag", tag), ("Child", new ConfigurationDefinition(child))]));
    }

    private static Type Slot(Assembly assembly, Type argument) => assembly.GetType("Probe.IProbe`1")!.MakeGenericType(argument);

    private static int compilations;

    private static Assembly Compile(string declarations)
    {
        var name = $"Probe{Interlocked.Increment(ref compilations)}";
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(IConfigurationNode).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(Usings + "\n" + declarations)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        result.Success.ShouldBeTrue(string.Join(Environment.NewLine, result.Diagnostics));
        image.Position = 0;
        return new AssemblyLoadContext(name).LoadFromStream(image);
    }
}
