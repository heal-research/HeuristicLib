using HEAL.HeuristicLib.Analyzers.Diagnostics;
using HEAL.HeuristicLib.Analyzers.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class ParameterCompletenessAnalyzerTests
{
    [Fact]
    public async Task UnmarkedRecordsExposeStoredSettingsAndIgnoreComputedProperties()
    {
        var diagnostics = await Analyze("""
            public record Consumer(int Count) : IConfigurationNode
            {
                public bool Enabled { get; init; }
                public int Total => Enabled ? Count : 0;
            }
            """);

        diagnostics.Select(d => d.Id).ShouldBe(["HLib0004", "HLib0004"]);
        diagnostics.ShouldContain(d => d.GetMessage().Contains("'Count'"));
        diagnostics.ShouldContain(d => d.GetMessage().Contains("'Enabled'"));
    }

    [Fact]
    public async Task DeclaredPropertyAccountsForItsBackingFieldOnly()
    {
        var diagnostics = await Analyze("""
            public record Consumer : IConfigurationNode
            {
                private readonly int count;
                public int Count { get => this.count; init => count = value; }
                public readonly bool Hidden;
                public static Parameter<Consumer, int> CountParameter { get; } =
                    new(nameof(Count), node => node.Count, (node, value) => node with { Count = value });
                public IReadOnlyList<IParameter> GetParameters() => [CountParameter];
            }
            """);

        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldContain("'Hidden'");
    }

    [Fact]
    public async Task MissingBaseAndForgottenDescriptorAreIndependent()
    {
        var diagnostics = await Analyze("""
            public record Consumer(int Count) : TournamentSelector<int>(3)
            {
                public static Parameter<Consumer, int> CountParameter { get; } =
                    new(nameof(Count), node => node.Count, (node, value) => node with { Count = value });
                public override IReadOnlyList<IParameter> GetParameters() => [];
            }
            """);

        diagnostics.Select(d => d.Id).Order().ShouldBe(["HLib0004", "HLib0005"]);
    }

    [Fact]
    public async Task HandwrittenAndGeneratedParametersCanCoexistInOneHierarchy()
    {
        var diagnostics = await Analyze("""
            public record Manual(int Count) : IConfigurationNode
            {
                public static Parameter<Manual, int> CountParameter { get; } =
                    new(nameof(Count), node => node.Count, (node, value) => node with { Count = value });
                public static IReadOnlyList<IParameter> Parameters { get; } = [CountParameter];
                public virtual IReadOnlyList<IParameter> GetParameters() => Parameters;
            }

            public sealed partial record Consumer : Manual
            {
                public Consumer(int count) : base(count) { }
                [Parameter] public bool Enabled { get; init; }
            }

            public sealed class Clock : IConfigurationNode
            {
                public int RuntimeValue { get; }
            }
            """);

        diagnostics.ShouldBeEmpty();
    }

    // The generated list holds the handwritten descriptor, so the analyzer still sees what neither part declares.
    [Fact]
    public async Task AGeneratedListWithAHandwrittenDescriptorIsFollowed()
    {
        var diagnostics = await Analyze("""
            public sealed partial record Consumer : IConfigurationNode
            {
                [Parameter] public int Count { get; init; }
                [Parameter] public object? Tag { get; init; }
                public static Parameter<Consumer, object?> TagParameter { get; } =
                    new(nameof(Tag), node => node.Tag, (node, value) => node with { Tag = value }) { IsNullable = true };
                private readonly int hidden;
            }
            """);

        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldContain("'hidden'");
    }

    // Each spelling declares Count and forgets Hidden.
    [Theory]
    [InlineData("nameof(Count)", "Consumer.Parameters")]
    [InlineData("CountKey", "Parameters")]
    public async Task QualifiedListsAndConstantNamesAreFollowed(string name, string list)
    {
        var diagnostics = await Analyze($$"""
            public record Consumer(int Count, int Hidden) : IConfigurationNode
            {
                private const string CountKey = "Count";
                public static Parameter<Consumer, int> CountParameter { get; } =
                    new({{name}}, node => node.Count, (node, value) => node with { Count = value });
                public static IReadOnlyList<IParameter> Parameters { get; } = [CountParameter];
                public IReadOnlyList<IParameter> GetParameters() => {{list}};
            }
            """);

        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldContain("'Hidden'");
    }

    [Fact]
    public async Task AGenericOverloadIsNotTheDeclaration()
    {
        var diagnostics = await Analyze("""
            public record Consumer(int Count) : IConfigurationNode
            {
                public IReadOnlyList<IParameter> GetParameters<T>() => [];
                public static Parameter<Consumer, int> CountParameter { get; } =
                    new(nameof(Count), node => node.Count, (node, value) => node with { Count = value });
                public IReadOnlyList<IParameter> GetParameters() => [CountParameter];
            }
            """);

        diagnostics.ShouldBeEmpty();
    }

    // An abstract declaration has no parameters to include, and the compiler rejects a call to it.
    [Theory]
    [InlineData("IConfigurationNode", "public abstract")]
    [InlineData("TournamentSelector<int>(3)", "public abstract override")]
    public async Task AnOverrideOfAnAbstractDeclarationHasNoBaseParameters(string contract, string declaration)
    {
        var diagnostics = await Analyze($$"""
            public abstract record Slot() : {{contract}}
            {
                {{declaration}} IReadOnlyList<IParameter> GetParameters();
            }

            public record Consumer(int Count) : Slot
            {
                public static Parameter<Consumer, int> CountParameter { get; } =
                    new(nameof(Count), node => node.Count, (node, value) => node with { Count = value });
                public override IReadOnlyList<IParameter> GetParameters() => [CountParameter];
            }
            """);

        diagnostics.ShouldBeEmpty();
    }

    // Only the declaration that a type overrides directly counts, not the abstract one further up.
    [Fact]
    public async Task AnOverrideOfAnImplementationIncludesItsParameters()
    {
        var diagnostics = await Analyze("""
            public abstract record Slot : IConfigurationNode
            {
                public abstract IReadOnlyList<IParameter> GetParameters();
            }

            public record Middle : Slot
            {
                public override IReadOnlyList<IParameter> GetParameters() => [];
            }

            public record Consumer : Middle
            {
                public override IReadOnlyList<IParameter> GetParameters() => [];
            }
            """);

        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldBe("Return base.GetParameters() as part of the parameters of 'Consumer'");
    }

    private static async Task<Diagnostic[]> Analyze(string source)
    {
        const string preamble = """
            using System.Collections.Generic;
            using HEAL.HeuristicLib;
            using HEAL.HeuristicLib.Evolutionary;

            """;
        var token = TestContext.Current.CancellationToken;
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = platform.Append(typeof(IConfigurationNode).Assembly.Location).Distinct()
            .Select(path => MetadataReference.CreateFromFile(path));
        var input = CSharpCompilation.Create("Consumer", [CSharpSyntaxTree.ParseText(preamble + source, cancellationToken: token)],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpGeneratorDriver.Create(new ParameterGenerator()).RunGeneratorsAndUpdateCompilation(input,
            out var compilation, out var errors, token);
        errors.ShouldBeEmpty();
        compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();

        var diagnostics = await compilation.WithAnalyzers([new ParameterCompletenessAnalyzer()]).GetAnalyzerDiagnosticsAsync(token);
        return [.. diagnostics];
    }
}
