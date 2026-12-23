using HEAL.HeuristicLib.Analyzers.Diagnostics;
using HEAL.HeuristicLib.Operators.Mutators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace HEAL.HeuristicLib.Tests.Operators;

public class OperatorAuthoringAnalyzerTests
{
    private const string Preamble = """
      using System.Collections.Generic;
      using HEAL.HeuristicLib.Execution;
      using HEAL.HeuristicLib.Operators;
      using HEAL.HeuristicLib.Operators.Interceptors;
      using HEAL.HeuristicLib.Operators.Mutators;
      using HEAL.HeuristicLib.Problems;
      using HEAL.HeuristicLib.Random;
      using HEAL.HeuristicLib.SearchSpaces;
      using HEAL.HeuristicLib.Algorithms;

      """;

    [Fact]
    public async Task StatelessMutator_RejectsMutationOfConfigurationMember()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record InvalidMutator : StatelessMutator<int>
          {
              private int calls;

              public override IReadOnlyList<int> Mutate(
                  IReadOnlyList<int> parents,
                  IRandomNumberGenerator random)
              {
                  calls++;
                  return parents;
              }
          }
          """);

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(OperatorAuthoringAnalyzer.ConfigurationMutationDiagnosticId);
        diagnostic.GetMessage().ShouldContain("calls");
    }

    [Fact]
    public async Task StatelessMutator_AllowsConfigurationInitializedBeforeExecution()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record ValidMutator(int Offset) : StatelessMutator<int>
          {
              public override IReadOnlyList<int> Mutate(
                  IReadOnlyList<int> parents,
                  IRandomNumberGenerator random) => parents;
          }
          """);

        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task OperatorConfiguration_AllowsObjectInitializerMemberWrites()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record ValidMutator : StatelessMutator<int>
          {
              private sealed class Result
              {
                  public int Value { get; init; }
              }

              public override IReadOnlyList<int> Mutate(
                  IReadOnlyList<int> parents,
                  IRandomNumberGenerator random)
              {
                  var result = new Result { Value = 1 };
                  return parents;
              }
          }
          """);

        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task OperatorConfiguration_AllowsWithExpressionsOfItsOwnType()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record ValidMutator(int Offset) : StatelessMutator<int>
          {
              public static System.Func<ValidMutator, int, ValidMutator> WithOffset { get; } = static (mutator, value) => mutator with { Offset = value };

              public ValidMutator Shifted => this with { Offset = Offset + 1 };

              public override IReadOnlyList<int> Mutate(
                  IReadOnlyList<int> parents,
                  IRandomNumberGenerator random) => parents;
          }
          """);

        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task ConfigurationMutationRule_CoversAssignmentsInArrayInitializers()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record InvalidMutator : StatelessMutator<int>
          {
              private int calls;

              public override IReadOnlyList<int> Mutate(
                  IReadOnlyList<int> parents,
                  IRandomNumberGenerator random)
              {
                  var values = new[] { calls = 7 };
                  return parents;
              }
          }
          """);

        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldContain("calls");
    }

    [Fact]
    public async Task ConfigurationMutationRule_CoversNestedMemberInitializers()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record InvalidMutator : StatelessMutator<int>
          {
              private sealed class Holder(InvalidMutator current)
              {
                  public InvalidMutator Current { get; } = current;
              }

              public int Value { get; set; }

              public override IReadOnlyList<int> Mutate(
                  IReadOnlyList<int> parents,
                  IRandomNumberGenerator random)
              {
                  var holder = new Holder(this) { Current = { Value = 7 } };
                  return parents;
              }
          }
          """);

        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldContain("Value");
    }

    [Fact]
    public async Task StatelessOperatorRule_UsesAuthoringShapeWithoutKnownBase()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record InvalidOperator : IOperator, IOperatorExecutor
          {
              private int calls;

              public InvalidOperator CreateExecutionNode(ResolutionScope scope) => this;

              public void Execute()
              {
                  calls++;
              }
          }
          """);

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(OperatorAuthoringAnalyzer.ConfigurationMutationDiagnosticId);
        diagnostic.GetMessage().ShouldContain("calls");
    }

    [Fact]
    public async Task ConfigurationMutationRule_CoversAlgorithms()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file sealed record InvalidAlgorithm : Algorithm<InvalidAlgorithm, int, PopulationState<int>>
          {
              public int Builds { get; set; }

              protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(
                  ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
              {
                  Builds++;
                  throw new System.NotSupportedException();
              }
          }
          """);

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(OperatorAuthoringAnalyzer.ConfigurationMutationDiagnosticId);
        diagnostic.GetMessage().ShouldContain("'Builds'");
    }

    [Fact]
    public async Task ConfigurationMutationRule_CoversConsumerDefinedRoles()
    {
        var diagnostics = await AnalyzeAsync(Preamble + """
          file interface ITickExecutor : IExecutor;

          file sealed class InvalidTicker : IConfigurationNode<ITickExecutor>
          {
              private int builds;

              public ITickExecutor CreateExecutionNode(ResolutionScope scope)
              {
                  builds = builds + 1;
                  throw new System.NotSupportedException();
              }
          }
          """);

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe(OperatorAuthoringAnalyzer.ConfigurationMutationDiagnosticId);
        diagnostic.GetMessage().ShouldContain("'builds'");
    }

    [Theory]
    [InlineData("(Calls, local) = (1, 2);", "Calls")]
    [InlineData("(Calls, (local, this.Offset)) = (1, (2, 3));", "Calls", "Offset")]
    [InlineData("((Calls), local) = (1, 2);", "Calls")]
    [InlineData("(Calls) = 1;", "Calls")]
    [InlineData("(this.Calls)++;", "Calls")]
    [InlineData("Calls >>>= 1;", "Calls")]
    [InlineData("this!.Calls = 1;", "Calls")]
    [InlineData("((Settings)this).Calls = 1;", "Calls")]
    [InlineData("((ICounter)this!).Calls++;", "Calls")]
    [InlineData("(this as ICounter)!.Calls = 1;", "Calls")]
    [InlineData("System.Threading.Interlocked.Increment(ref total);", "total")]
    [InlineData("int.TryParse(\"1\", out this.total);", "total")]
    [InlineData("Swap(ref (total), ref ((Settings)this!).count);", "total", "count")]
    [InlineData("Swap(second: ref count, first: ref local);", "count")]
    public async Task ConfigurationMutationRule_ReportsEachMemberWrittenOnTheCurrentInstance(string statement, params string[] members)
    {
        var diagnostics = await AnalyzeAsync(SettingsRunning(statement));

        diagnostics.Select(static diagnostic => diagnostic.GetMessage().Split('\'')[1]).ShouldBe(members, ignoreOrder: true);
    }

    [Theory]
    [InlineData("((Other)this).Calls = 1;")]
    [InlineData("(another.Calls, local) = (1, 2);")]
    [InlineData("(var first, local) = (1, 2);")]
    [InlineData("var created = new Settings { Calls = 1, Offset = 2 };")]
    [InlineData("var changed = this! with { Calls = 1 };")]
    [InlineData("Swap(ref another.total, ref local);")]
    [InlineData("int.TryParse(\"1\", out var parsed);")]
    [InlineData("int.TryParse(\"1\", out _);")]
    [InlineData("local = Read(ref total);")]
    [InlineData("local = Read(in total);")]
    [InlineData("local = System.Threading.Volatile.Read(ref total);")]
    public async Task ConfigurationMutationRule_AllowsWritesToOtherInstancesAndReads(string statement)
    {
        var diagnostics = await AnalyzeAsync(SettingsRunning(statement));

        diagnostics.ShouldBeEmpty();
    }

    // The constructor initializes its own instance, so its writes are allowed in every case.
    private static string SettingsRunning(string statement)
    {
        return Preamble + $$"""
            file interface ICounter
            {
                int Calls { get; set; }
            }

            file sealed class Other
            {
                public int Calls { get; set; }
            }

            file sealed record Settings : ICounter, IConfigurationNode
            {
                private int total;
                private int count;

                public Settings()
                {
                    (Calls, Offset) = (1, 2);
                    Swap(ref total, ref count);
                }

                public int Calls { get; set; }
                public int Offset { get; set; }

                public static explicit operator Other(Settings settings) => new Other();

                private static void Swap(ref int first, ref int second) => (first, second) = (second, first);

                private static int Read(ref readonly int value) => value;

                public void Run(Settings another)
                {
                    var local = 0;
                    {{statement}}
                }
            }
            """;
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
    {
        var platformAssemblies = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
            ?.Split(Path.PathSeparator)
            .Select(static path => MetadataReference.CreateFromFile(path))
            ?? [];

        var projectAssemblies = new[]
        {
            typeof(Mutator<>).Assembly.Location,
            typeof(IOperator<,>).Assembly.Location
        }.Distinct().Select(static path => MetadataReference.CreateFromFile(path));

        var compilation = CSharpCompilation.Create(
            assemblyName: "OperatorAuthoringAnalyzerTest",
            syntaxTrees:
            [
                CSharpSyntaxTree.ParseText(
                    source,
                CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview))
            ],
            references: platformAssemblies.Concat(projectAssemblies),
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        compilation.GetDiagnostics()
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ShouldBeEmpty();

        var analyzerDiagnostics = await compilation
            .WithAnalyzers([new OperatorAuthoringAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();

        return [.. analyzerDiagnostics.Where(static diagnostic => diagnostic.Id == OperatorAuthoringAnalyzer.ConfigurationMutationDiagnosticId)];
    }
}
