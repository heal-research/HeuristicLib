using HEAL.HeuristicLib.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace HEAL.HeuristicLib.Tests.Core.ConfigurationNodes;

public sealed class RetainedCollectionAnalyzerTests
{
    // Collection types: interfaces, abstract classes, arrays and System types are violations; other types need IEquatable<Self>.
    [Theory]
    [InlineData("IEnumerable")]
    [InlineData("IEnumerable<int>")]
    [InlineData("IReadOnlyList<int>")]
    [InlineData("IReadOnlyDictionary<string, int>")]
    [InlineData("int[]")]
    [InlineData("int[,]")]
    [InlineData("List<int>")]
    [InlineData("ImmutableArray<int>")]
    [InlineData("ArraySegment<int>")]
    [InlineData("ImmutableHashSet<int>")]
    [InlineData("Dictionary<string, int>")]
    [InlineData("Vector<double>")]
    [InlineData("ReferenceEqualList")]
    [InlineData("EquatableToOthersList")]
    [InlineData("EquatableToObjectList")]
    [InlineData("AbstractValueEqualList")]
    [InlineData("List<int>?")]
    public async Task CollectionWithoutValueEquality_IsReported(string type)
    {
        var diagnostics = await Analyze($"public record Consumer({type} Items) : IConfigurationNode;");

        ShouldReport(diagnostics, "'Items'", $"'{type}'");
    }

    [Theory]
    [InlineData("ValueArray<int>")]
    [InlineData("ValueMap<string, int>")]
    [InlineData("RealVector")]
    [InlineData("IntegerVector")]
    [InlineData("BoolVector")]
    [InlineData("Permutation")]
    [InlineData("ObjectiveVector")]
    [InlineData("RealMatrix")]
    [InlineData("ValueEqualList")]
    [InlineData("DerivedValueEqualList")]
    [InlineData("ConcreteValueEqualList")]
    [InlineData("SystemExtensions.ValueEqualList")]
    [InlineData("RealVector?")]
    [InlineData("string")]
    [InlineData("object")]
    [InlineData("Func<IReadOnlyList<int>, int[]>")]
    public async Task ValueEqualCollectionOrOtherType_IsAllowed(string type)
    {
        var diagnostics = await Analyze($"public record Consumer({type} Value) : IConfigurationNode;");

        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("ImmutableArray<int>?", "ImmutableArray<int>")]
    [InlineData("(int Count, List<int> Items)", "List<int>")]
    [InlineData("ValueArray<int[]>", "int[]")]
    [InlineData("ValueMap<string, ValueArray<List<int>>>", "List<int>")]
    public async Task CollectionInsideAHeldValue_IsReported(string type, string violation)
    {
        var diagnostics = await Analyze($"public record Consumer({type} Value) : IConfigurationNode;");

        ShouldReport(diagnostics, "'Value'", $"'{violation}'");
    }

    [Theory]
    [InlineData("public int[] Items { get; init; } = [];")]
    [InlineData("private readonly int[] Items = [];")]
    [InlineData("public int[] Items { get => field; init => field = value; } = [];")]
    public async Task EveryStoredMember_IsChecked(string member)
    {
        var diagnostics = await Analyze($$"""
            public record Consumer : IConfigurationNode
            {
                {{member}}
            }
            """);

        ShouldReport(diagnostics, "'Items'", "'int[]'");
    }

    [Theory]
    [InlineData("public int[] Items => [];")]
    [InlineData("public static int[] Items { get; } = [];")]
    [InlineData("public IReadOnlyList<int> Read(int[] items) => items;")]
    public async Task MembersWithoutInstanceStorage_AreIgnored(string member)
    {
        var diagnostics = await Analyze($$"""
            public record Consumer : IConfigurationNode
            {
                {{member}}
            }
            """);

        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("public record struct Consumer(int[] Items) : IConfigurationNode;", 1)]
    [InlineData("public record Consumer(int[] Items) : TournamentSelector<int>(3);", 1)]
    [InlineData("public sealed class Consumer(int[] items) : IConfigurationNode { public int[] Items { get; } = items; }", 0)]
    [InlineData("public record Consumer(int[] Items);", 0)]
    public async Task OnlyConfigurationRecords_AreChecked(string declaration, int expected)
    {
        var diagnostics = await Analyze(declaration);

        diagnostics.Length.ShouldBe(expected);
    }

    [Fact]
    public async Task EnumerableConfigurationRecord_IsReportedWhereItIntroducesTheInterface()
    {
        var diagnostics = await Analyze("""
            public record Batch(ValueArray<int> Items) : IConfigurationNode, IEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator() => ((IEnumerable<int>)Items).GetEnumerator();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public record NamedBatch(ValueArray<int> Items, string Name) : Batch(Items);
            """);

        ShouldReport(diagnostics, "'Batch'", "implements IEnumerable");
    }

    [Fact]
    public async Task ConfigurationRecordWithAnEnumerableOrdinaryBase_IsReported()
    {
        var diagnostics = await Analyze("""
            public record Batch : IEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator() => throw new NotSupportedException();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public record Consumer : Batch, IConfigurationNode;
            """);

        ShouldReport(diagnostics, "'Consumer'", "implements IEnumerable");
    }

    private static void ShouldReport(Diagnostic[] diagnostics, params string[] messageParts)
    {
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("HLib0007");
        foreach (var part in messageParts)
            diagnostic.GetMessage().ShouldContain(part);
    }

    private static async Task<Diagnostic[]> Analyze(string source)
    {
        const string preamble = """
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using HEAL.HeuristicLib;
            using HEAL.HeuristicLib.BoolVectors;
            using HEAL.HeuristicLib.Evolutionary;
            using HEAL.HeuristicLib.IntegerVectors;
            using HEAL.HeuristicLib.Numerics;
            using HEAL.HeuristicLib.Permutations;
            using HEAL.HeuristicLib.RealVectors;
            using HEAL.HeuristicLib.Representations;

            public class ReferenceEqualList : IEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator() => throw new NotSupportedException();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public sealed class EquatableToOthersList : ReferenceEqualList, IEquatable<int>
            {
                public bool Equals(int other) => false;
            }

            public class ValueEqualList : ReferenceEqualList, IEquatable<ValueEqualList>
            {
                public bool Equals(ValueEqualList? other) => other is not null;
                public override bool Equals(object? obj) => Equals(obj as ValueEqualList);
                public override int GetHashCode() => 0;
            }

            public sealed class DerivedValueEqualList : ValueEqualList;

            public sealed class EquatableToObjectList : ReferenceEqualList, IEquatable<object>;

            public abstract class AbstractValueEqualList : ReferenceEqualList, IEquatable<AbstractValueEqualList>
            {
                public bool Equals(AbstractValueEqualList? other) => other is not null;
                public override bool Equals(object? obj) => Equals(obj as AbstractValueEqualList);
                public override int GetHashCode() => 0;
            }

            public sealed class ConcreteValueEqualList : AbstractValueEqualList;

            namespace SystemExtensions
            {
                public sealed class ValueEqualList : ReferenceEqualList, IEquatable<ValueEqualList>
                {
                    public bool Equals(ValueEqualList? other) => other is not null;
                    public override bool Equals(object? obj) => Equals(obj as ValueEqualList);
                    public override int GetHashCode() => 0;
                }
            }

            """;
        var token = TestContext.Current.CancellationToken;
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = platform.Append(typeof(IConfigurationNode).Assembly.Location).Distinct()
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Consumer", [CSharpSyntaxTree.ParseText(preamble + source, cancellationToken: token)],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();

        var diagnostics = await compilation.WithAnalyzers([new RetainedCollectionAnalyzer()]).GetAnalyzerDiagnosticsAsync(token);
        return [.. diagnostics];
    }
}
