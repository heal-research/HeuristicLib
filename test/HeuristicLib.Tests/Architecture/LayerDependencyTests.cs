using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static HEAL.HeuristicLib.Tests.Architecture.SourceCompilation;

namespace HEAL.HeuristicLib.Tests.Architecture;

public sealed class LayerDependencyTests
{
    private const string MainRoot = "src/HeuristicLib/";
    private const string ExperimentalRoot = "src/HeuristicLib.Experimental/";

    private static readonly Lazy<IAssemblySymbol> MainSource = new(() => CreateMainCompilation(FindRepositoryRoot()).Compilation.Assembly);

    private static readonly string[] SharedNamespaces =
    [
        "HEAL.HeuristicLib",
        "HEAL.HeuristicLib.Algorithms",
        "HEAL.HeuristicLib.Execution",
        "HEAL.HeuristicLib.Numerics",
        "HEAL.HeuristicLib.Numerics.AutomaticDifferentiation",
        "HEAL.HeuristicLib.Numerics.LeastSquares",
        "HEAL.HeuristicLib.Operators",
        "HEAL.HeuristicLib.Problems",
        "HEAL.HeuristicLib.Random",
        "HEAL.HeuristicLib.Representations",
    ];

    [Fact]
    public void SourceDependencies_RespectLayerBoundaries()
    {
        var actual = FindViolations();
        actual.ShouldBeEmpty();
    }

    [Fact]
    public void IterativeAlgorithmBases_RequireAnIterativeExecutorFromTheirHook()
    {
        var (compilation, _) = CreateMainCompilation(FindRepositoryRoot());
        foreach (var arity in new[] { 3, 5 })
        {
            var algorithm = compilation.Assembly.GetTypeByMetadataName($"HEAL.HeuristicLib.Algorithms.IterativeAlgorithm`{arity}")!;
            var hook = algorithm.GetMembers().OfType<IMethodSymbol>()
                .Single(method => method.IsAbstract && !method.IsImplicitlyDeclared);

            hook.Name.ShouldBe("CreateExecutor");
            hook.DeclaredAccessibility.ShouldBe(Accessibility.Protected);
            hook.Parameters.ShouldHaveSingleItem().Type.OriginalDefinition.ToDisplayString()
                .ShouldBe("HEAL.HeuristicLib.Execution.ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState>");
            hook.ReturnType.ToDisplayString().ShouldBe("HEAL.HeuristicLib.Algorithms.IterativeAlgorithmExecutor<TSearchState>");
        }
    }

    [Fact]
    public void CorePublicTypes_LiveInTheirAgreedConcepts()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);

        // Reviewed ownership boundaries only; the layer rules rely on these folders.
        AssertPublicTypeLocations(compilation, repositoryRoot, MainRoot,
        [
            ("Execution.IExecutionNode", "Execution/"),
            ("Operators.IAdaptation", "Operators/BaseClasses/Adaptation/"),
            ("Operators.Adaptation`1", "Operators/BaseClasses/Adaptation/"),
            ("ScaleAdaptation", "Operators/Adaptation/"),
            ("Operators.AdaptedScale", "Operators/BaseClasses/Adaptation/"),
            ("OffsetAdaptation", "Operators/Adaptation/"),
            ("Operators.AdaptedOffset", "Operators/BaseClasses/Adaptation/"),
            ("CountAccumulator", "Observation/"),
            ("DurationAccumulator", "Observation/"),
            ("SearchConfigurationValidation", "Configuration/"),
            ("ValidationReport", "Configuration/"),
            ("Execution.ValidationContext", "Execution/"),
            ("ValidationDiagnostic", "Configuration/"),
            ("ValidationLocation", "Configuration/"),
            ("ValidationSegment", "Configuration/"),
            ("ValidationCodes", "Configuration/"),
            ("AlgorithmRun", "Runs/"),
            ("AlgorithmRun`4", "Runs/"),
            ("ExecutionStream`1", "Runs/"),
            ("RunLifecycleState", "Runs/"),
            ("Execution.BatchExecution", "Execution/Concurrency/"),
            ("ISubstitution", "Configuration/"),
            ("Execution.RunResults", "Execution/"),
            ("Execution.IRunResult", "Execution/"),
            ("RandomProfile", "Random/"),
            ("Random.IRandomEngine", "Random/Engines/"),
            ("Random.IKeyCombiner", "Random/Engines/"),
            ("Operators.OperatorContractComposition", "Operators/BaseClasses/"),
            ("Operators.OperatorContractVerification", "Operators/BaseClasses/"),
            ("Evolutionary.CrowdingDistance", "Algorithms/Evolutionary/"),
            ("Analysis.AlgorithmObservation`2", "Analysis/BaseClasses/Observation/Algorithms/"),
            ("Analysis.AlgorithmCallObservation`2", "Analysis/BaseClasses/Observation/Algorithms/"),
            ("AlgorithmCallEvent", "Observation/Algorithms/"),
            ("Analysis.AlgorithmSource`3", "Analysis/BaseClasses/Observation/Algorithms/"),
            ("CountedAlgorithm`3", "Observation/Algorithms/"),
            ("TimedAlgorithm`2", "Observation/Algorithms/"),
            ("Analysis.ObservedAlgorithm`3", "Analysis/BaseClasses/Observation/Algorithms/"),
            ("Analysis.ObservationSource`1", "Analysis/BaseClasses/Observation/"),
            ("Analysis.InvocationSource`3", "Analysis/BaseClasses/Observation/"),
            ("Analysis.IObservationReceiver`1", "Analysis/BaseClasses/Observation/"),
            ("IClock", "Observation/"),
            ("IClock`1", "Observation/"),
            ("IClockReading", "Observation/"),
            ("IClockReading`1", "Observation/"),
            ("CounterClock", "Observation/"),
            ("DurationClock", "Observation/"),
            ("ElapsedClock", "Observation/"),
            ("Clock", "Observation/"),
            ("Counter", "Observation/"),
            ("Duration", "Observation/"),
            ("CountedOperator`2", "Observation/"),
            ("TimedOperator`2", "Observation/"),
            ("Analysis.ObservedOperator`3", "Analysis/BaseClasses/Observation/"),
            ("Analysis.Analyzer`1", "Analysis/BaseClasses/"),
            ("Analyzer", "Analysis/"),
            ("StateTerminatedAlgorithm`2", "Algorithms/"),
            ("AlgorithmDurationBudgetAlgorithm`2", "Algorithms/"),
            ("OperatorCountBudgetAlgorithm`2", "Observation/Algorithms/"),
            ("OperatorDurationBudgetAlgorithm`2", "Observation/Algorithms/"),
            ("AnyTerminator`1", "Operators/Terminators/"),
            ("AllTerminator`1", "Operators/Terminators/"),
            ("ISearchState", "Algorithms/"),
            ("Algorithms.SearchState", "Algorithms/BaseClasses/"),
            ("TraceAnalyzer`2", "Analysis/"),
            ("Experiments.ExperimentRun`5", "Runs/Experiments/"),
            ("Configuration.ConfigurationAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationOptionAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationChoiceAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationArgumentAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationHelpAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationConverterAttribute", "Configuration/Documents/"),
        ]);
    }

    [Fact]
    public void DynamicAnalysisTypes_BelongToTheExperimentalDynamicAnalysis()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateCompilation(repositoryRoot, "HeuristicLib.Experimental", includeMain: true);

        AssertPublicTypeLocations(compilation, repositoryRoot, ExperimentalRoot,
        [
            ("DynamicProblems.EpochClock`2", "Problems/DynamicProblems/Analysis/"),
            ("DynamicProblems.DynamicClocks", "Problems/DynamicProblems/Analysis/"),
            ("DynamicProblems.EpochWork", "Problems/DynamicProblems/Analysis/"),
            ("DynamicProblems.EpochWorkTrace", "Problems/DynamicProblems/Analysis/"),
            ("DynamicProblems.BestBeforeChangePerformanceAnalyzer`3", "Problems/DynamicProblems/Analysis/"),
            ("DynamicProblems.BestBeforeChangePerformanceEntry`1", "Problems/DynamicProblems/Analysis/"),
            ("DynamicProblems.BestBeforeChangePerformance`1", "Problems/DynamicProblems/Analysis/"),
        ]);
    }

    private static void AssertPublicTypeLocations(CSharpCompilation compilation, string repositoryRoot,
        string projectRoot, (string Name, string Folder)[] expectedTypes)
    {
        foreach (var (name, folder) in expectedTypes)
        {
            var type = compilation.Assembly.GetTypeByMetadataName("HEAL.HeuristicLib." + name);
            type.ShouldNotBeNull($"{name} must belong to {projectRoot} in its agreed namespace.");
            type.DeclaredAccessibility.ShouldBe(Accessibility.Public);
            var sourcePaths = type.DeclaringSyntaxReferences.Select(reference =>
                Path.GetRelativePath(repositoryRoot, reference.SyntaxTree.FilePath).Replace('\\', '/')).ToArray();
            sourcePaths.ShouldNotBeEmpty();
            sourcePaths.ShouldAllBe(path => path.StartsWith(projectRoot + folder, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void SemanticCheck_CatchesAQualifiedForbiddenReference()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            """
            namespace HEAL.HeuristicLib.Operators;
            internal class LayerProbe
            {
                private HEAL.HeuristicLib.TraceAnalyzer<int, int>? analyzer;
                private HEAL.HeuristicLib.Configuration.ConfigurationCatalog? catalog;
            }
            """,
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "BaseClasses", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        var violations = ScanTree(compilation, probe, repositoryRoot);
        violations.ShouldContain("src/HeuristicLib/Operators/BaseClasses/LayerProbe.cs | Content -> Analysis");
        violations.ShouldContain("src/HeuristicLib/Operators/BaseClasses/LayerProbe.cs | Content -> Configuration");
    }

    [Theory]
    [InlineData("Analysis/BaseClasses/Observation", "Analysis", "Observation")]
    [InlineData("Analysis/BaseClasses/Observation/Algorithms", "Analysis", "Observation")]
    [InlineData("Configuration/Documents", "Configuration", "Configuration")]
    [InlineData("Representations/Permutations", "Permutations", "Content")]
    [InlineData("Operators/Composition", "Composition", "Content")]
    [InlineData("Algorithms/Evolutionary/Selectors", "Evolutionary", "Content")]
    [InlineData("Operators/BaseClasses/Mutators", "Operators", "Content")]
    [InlineData("Operators", "", "Content")]
    [InlineData("Representations", "", "Vocabulary")]
    [InlineData("Observation", "", "Observation")]
    [InlineData("Observation/Algorithms", "", "Observation")]
    [InlineData("Execution", "Execution", "Execution")]
    [InlineData("Configuration", "", "Execution")]
    [InlineData("Runs", "", "RunHosting")]
    [InlineData("Runs/Experiments", "Experiments", "RunHosting")]
    public void SemanticCheck_KeepsContentObservationAndResolutionFreeOfAnalyzers(string folder, string declaredNamespace, string kind)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var declared = declaredNamespace.Length == 0 ? "HEAL.HeuristicLib" : $"HEAL.HeuristicLib.{declaredNamespace}";
        var probe = CSharpSyntaxTree.ParseText(
            $"namespace {declared}; internal class LayerProbe {{ private HEAL.HeuristicLib.TraceAnalyzer<int, int>? analyzer; }}",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, folder, "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot).ShouldContain($"src/HeuristicLib/{folder}/LayerProbe.cs | {kind} -> Analysis");
    }

    // Counters and timers share the main namespace with the analyzers, so each use is judged by the folder of its type.
    [Fact]
    public void SemanticCheck_AllowsObservationsButNotAnalyzersInContent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var counting = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Composition; internal class CountingProbe { private Counter? counter; private CountAccumulator? count; private ElapsedClock? clock; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "Composition", "CountingProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var tracing = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Composition; internal class TracingProbe { private AggregateAnalyzer<int, int>? analyzer; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "Composition", "TracingProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(counting, tracing);

        ScanTree(compilation, counting, repositoryRoot).ShouldBeEmpty();
        ScanTree(compilation, tracing, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Operators/Composition/TracingProbe.cs | Content -> Analysis");
    }

    // Experimental reads the main analyzers from metadata and keeps its own analyzers of dynamic problems beside them.
    [Theory]
    [InlineData("HEAL.HeuristicLib.TraceAnalyzer<int, int>")]
    [InlineData("HEAL.HeuristicLib.DynamicProblems.BestBeforeChangePerformanceEntry<int>")]
    public void SemanticCheck_CatchesAnalyzersInExperimentalContent(string analyzer)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateCompilation(repositoryRoot, "HeuristicLib.Experimental", includeMain: true);
        var probe = CSharpSyntaxTree.ParseText(
            $"namespace HEAL.HeuristicLib.DynamicProblems; internal class LayerProbe {{ private {analyzer}? analyzer; }}",
            SourceParseOptions,
            Path.Combine(repositoryRoot, ExperimentalRoot, "Problems", "DynamicProblems", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldContain("src/HeuristicLib.Experimental/Problems/DynamicProblems/LayerProbe.cs | Content -> Analysis");
    }

    [Theory]
    [InlineData("Operators", "HEAL.HeuristicLib.RealVectors.RealVector", "RealVectors")]
    [InlineData("Representations", "HEAL.HeuristicLib.TestFunctions.ITestFunction", "TestFunctions")]
    [InlineData("Runs", "HEAL.HeuristicLib.Experiments.ExperimentTrialException", "Experiments")]
    [InlineData("Operators/BaseClasses", "HEAL.HeuristicLib.Composition.NamedOperator<int, int>", "Composition")]
    [InlineData("Algorithms/BaseClasses", "HEAL.HeuristicLib.Evolutionary.GeneticAlgorithm<int>", "Evolutionary")]
    [InlineData("Problems/BaseClasses", "HEAL.HeuristicLib.Permutations.Permutation", "Permutations")]
    [InlineData("Representations/BaseClasses", "HEAL.HeuristicLib.Analysis.IObservationReceiver<int>", "Analysis")]
    [InlineData("Representations/BaseClasses", "HEAL.HeuristicLib.Counter", "Observation")]
    [InlineData("Algorithms", "HEAL.HeuristicLib.CountAccumulator", "Observation")]
    [InlineData("Execution", "HEAL.HeuristicLib.Duration", "Observation")]
    [InlineData("Analysis/BaseClasses", "HEAL.HeuristicLib.Evolutionary.GeneticAlgorithm<int>", "Evolutionary")]
    [InlineData("Analysis/BaseClasses/Observation", "HEAL.HeuristicLib.Composition.NamedOperator<int, int>", "Composition")]
    [InlineData("Analysis", "HEAL.HeuristicLib.Permutations.Permutation", "Permutations")]
    [InlineData("Random/Engines", "HEAL.HeuristicLib.RealVectors.RealVector", "RealVectors")]
    [InlineData("Observation", "HEAL.HeuristicLib.RealVectors.RealVector", "RealVectors")]
    [InlineData("Execution", "HEAL.HeuristicLib.MachineLearning.DataFrame", "MachineLearning")]
    [InlineData("Execution", "HEAL.HeuristicLib.Configuration.ConfigurationCatalog", "Configuration")]
    public void SemanticCheck_KeepsSharedNamespacesFreeOfChoices(string folder, string type, string concept)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            $"namespace HEAL.HeuristicLib; internal class LayerProbe {{ private {type}? value; }}",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, folder, "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldContain($"src/HeuristicLib/{folder}/LayerProbe.cs | Shared -> {concept}");
    }

    // A directive alone is a violation, also when only a documentation link needs it.
    [Theory]
    [InlineData("Analysis")]
    [InlineData("Composition")]
    [InlineData("RealVectors")]
    public void SemanticCheck_KeepsSharedNamespacesFromImportingChoices(string concept)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            $"using HEAL.HeuristicLib.{concept}; namespace HEAL.HeuristicLib; internal class LayerProbe;",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldBe([$"src/HeuristicLib/Operators/LayerProbe.cs | Shared -> {concept}"]);
    }

    [Fact]
    public void SemanticCheck_AllowsNumericsRandomAndDeclarationsInSharedNamespaces()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            """
            using HEAL.HeuristicLib.Configuration;
            using HEAL.HeuristicLib.Numerics;
            using HEAL.HeuristicLib.Random;
            namespace HEAL.HeuristicLib.Operators;
            [Configuration("Probe.Shared")]
            internal sealed class SharedProbe { private RealMatrix? matrix; private IRandomEngine? engine; }
            """,
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "BaseClasses", "SharedProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Gadgets")]
    [InlineData("BaseClasses")]
    [InlineData("Interop")]
    public void SemanticCheck_ReportsAFileInAnUnclassifiedFolder(string folder)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib; internal class LayerProbe;",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, folder, "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldBe([$"src/HeuristicLib/{folder}/LayerProbe.cs | Unclassified"]);
    }

    [Fact]
    public void SemanticCheck_CatchesGlobalUsingAndInternalAccess()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "global using HEAL.HeuristicLib.Analysis; global using Probe = HEAL.HeuristicLib.TraceAnalyzer<int, int>; namespace HEAL.HeuristicLib.Operators; internal class LayerProbe { object Empty => new HEAL.HeuristicLib.Execution.RunResults(System.TimeProvider.System); }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "BaseClasses", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        var violations = ScanTree(compilation, probe, repositoryRoot).ToArray();
        violations.ShouldContain("src/HeuristicLib/Operators/BaseClasses/LayerProbe.cs | Content -> Analysis");
        violations.ShouldContain("src/HeuristicLib/Operators/BaseClasses/LayerProbe.cs | Shared -> Analysis");
        violations.ShouldContain("src/HeuristicLib/Operators/BaseClasses/LayerProbe.cs | OutsideExecution -> ResolutionInternal");
    }

    [Fact]
    public void SemanticCheck_DistinguishesConcreteAlgorithmsAndEncodings()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var hostProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class HostProbe { private HEAL.HeuristicLib.Evolutionary.GeneticAlgorithm<int>? algorithm; object Empty => new RunResults(TimeProvider.System); }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Runs", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var objectiveProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib; internal class ObjectiveProbe { private HEAL.HeuristicLib.Permutations.Permutation? order; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Objectives", "ObjectiveProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(hostProbe, objectiveProbe);

        ScanTree(compilation, hostProbe, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Runs/HostProbe.cs | RunHosting -> ConcreteAlgorithm");
        ScanTree(compilation, hostProbe, repositoryRoot)
            .ShouldNotContain("src/HeuristicLib/Runs/HostProbe.cs | OutsideExecution -> ResolutionInternal");
        ScanTree(compilation, objectiveProbe, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Objectives/ObjectiveProbe.cs | Domain -> Permutations");
    }

    [Theory]
    [InlineData("RunResults", "new RunResults(TimeProvider.System)")]
    [InlineData("RunResults", "new(TimeProvider.System)")]
    [InlineData("ResolutionScope", "ResolutionScope.Create(TimeProvider.System)")]
    public void SemanticCheckKeepsResultStorageOutOfContent(string type, string operation)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            $"namespace HEAL.HeuristicLib.Execution; internal class HostProbe {{ {type} Value => {operation}; }}",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "Composition", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Operators/Composition/HostProbe.cs | OutsideExecution -> ResolutionInternal");
    }

    [Theory]
    [InlineData("Execution")]
    [InlineData("Execution/Concurrency")]
    [InlineData("Configuration")]
    public void SemanticCheckKeepsResolutionInternalsOutOfContracts(string folder)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class ContractProbe { object Value => new RunResults(TimeProvider.System); }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, folder, "ContractProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldContain($"src/HeuristicLib/{folder}/ContractProbe.cs | OutsideExecution -> ResolutionInternal");
    }

    [Fact]
    public void SemanticCheckAllowsPublicResultLookupInContent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class HostProbe(RunResults results, IConfigurationNode<IRunResult> analyzer) { object Value => results.Result(analyzer); }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "Composition", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldNotContain("src/HeuristicLib/Operators/Composition/HostProbe.cs | OutsideExecution -> ResolutionInternal");
    }

    [Fact]
    public void SemanticCheck_AllowsPublicExecutionTypesInHosting()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class HostProbe { private Substitution? substitution; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Runs", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot).ShouldBeEmpty();
    }

    [Fact]
    public void SemanticCheck_KeepsConfigurationAndRunHostingIndependent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var configurationProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Configuration; internal class HostProbe { private HEAL.HeuristicLib.RunLifecycleState state; private HEAL.HeuristicLib.Experiments.ExperimentTrialException? failure; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Configuration", "Documents", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var runProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class HostProbe { private HEAL.HeuristicLib.Configuration.ConfigurationCatalog? catalog; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Runs", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var experimentProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Experiments; internal class ExperimentProbe { private HEAL.HeuristicLib.Configuration.ConfigurationDocument? document; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Runs", "Experiments", "ExperimentProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(configurationProbe, runProbe, experimentProbe);

        ScanTree(compilation, configurationProbe, repositoryRoot)
            .ShouldBe(["src/HeuristicLib/Configuration/Documents/HostProbe.cs | Configuration -> RunHosting"]);
        ScanTree(compilation, runProbe, repositoryRoot)
            .ShouldBe(
            [
                "src/HeuristicLib/Runs/HostProbe.cs | RunHosting -> Configuration",
                "src/HeuristicLib/Runs/HostProbe.cs | Shared -> Configuration",
            ], ignoreOrder: true);
        ScanTree(compilation, experimentProbe, repositoryRoot)
            .ShouldBe(["src/HeuristicLib/Runs/Experiments/ExperimentProbe.cs | RunHosting -> Configuration"]);
    }

    [Fact]
    public void SemanticCheck_AllowsConfigurationDeclarationsBelowHosting()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var contentProbe = CSharpSyntaxTree.ParseText(
            """
            using HEAL.HeuristicLib.Configuration;
            namespace HEAL.HeuristicLib.Composition;
            [Configuration("Probe.Declared")]
            internal sealed class DeclarationProbe<[ConfigurationChoice("Mode")] TMode>([ConfigurationArgument("Size")] int size);
            """,
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "Composition", "DeclarationProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var declarationProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Configuration; internal class DeclarationProbe { private ConfigurationAttribute? declaration; private ConfigurationCatalog? catalog; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Configuration", "Declarations", "DeclarationProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(contentProbe, declarationProbe);

        ScanTree(compilation, contentProbe, repositoryRoot).ShouldBeEmpty();
        ScanTree(compilation, declarationProbe, repositoryRoot)
            .ShouldBe(["src/HeuristicLib/Configuration/Declarations/DeclarationProbe.cs | Declarations -> Configuration"]);
    }

    [Fact]
    public void SemanticCheck_AllowsOnlyStoredValuesOfHostingAndOnlyInAnalysis()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var stored = Probe("Analysis/Results/StoredProbe.cs",
            "private ConfigurationValue.Sequence? value; private IConfigurationValueConverter<int>? converter;");
        var converter = Probe("Analysis/Results/ConverterProbe.cs", "private PermutationConverter? converter;");
        var catalog = Probe("Analysis/Results/CatalogProbe.cs", "private ConfigurationCatalog? catalog;");
        var elsewhere = Probe("Problems/ElsewhereProbe.cs", "private ConfigurationValue? value;");
        compilation = compilation.AddSyntaxTrees(stored, converter, catalog, elsewhere);

        ScanTree(compilation, stored, repositoryRoot).ShouldBeEmpty();
        ScanTree(compilation, converter, repositoryRoot)
            .ShouldBe(["src/HeuristicLib/Analysis/Results/ConverterProbe.cs | Shared -> Configuration"]);
        ScanTree(compilation, catalog, repositoryRoot)
            .ShouldBe(["src/HeuristicLib/Analysis/Results/CatalogProbe.cs | Shared -> Configuration"]);
        ScanTree(compilation, elsewhere, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Problems/ElsewhereProbe.cs | Shared -> Configuration");

        SyntaxTree Probe(string file, string members)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            return CSharpSyntaxTree.ParseText(
                $"using HEAL.HeuristicLib.Configuration; namespace HEAL.HeuristicLib; internal class {name} {{ {members} }}",
                SourceParseOptions, Path.Combine(repositoryRoot, MainRoot, file), cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    // Hosting types share the namespace of the declarations that content imports, so each use has to be caught by its type.
    [Fact]
    public void SemanticCheck_CatchesHostingTypesBesideImportedDeclarations()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        string[] uses =
        [
            "internal class HostingProbe0 { private ConfigurationCatalog? catalog; }",
            "internal class HostingProbe1 { private object shape = new ParameterShape.Real(); }",
            "internal class HostingProbe2 { private string? json = ConfigurationJson.Write(null!); }",
            "[ConfigurationConverter] internal class HostingProbe3;"
        ];
        var probes = uses.Select((use, i) => CSharpSyntaxTree.ParseText(
            $"using HEAL.HeuristicLib.Configuration; namespace HEAL.HeuristicLib.Composition; {use}",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Operators", "Composition", $"HostingProbe{i}.cs"),
            cancellationToken: TestContext.Current.CancellationToken)).ToArray();
        compilation = compilation.AddSyntaxTrees(probes);

        probes.SelectMany(probe => ScanTree(compilation, probe, repositoryRoot))
            .ShouldBe(uses.Select((_, i) => $"src/HeuristicLib/Operators/Composition/HostingProbe{i}.cs | Content -> Configuration"));
    }

    // Experimental references the main library as metadata, which has no folders of its own.
    [Fact]
    public void SemanticCheck_DistinguishesDeclarationsFromHostingInExperimentalContent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateCompilation(repositoryRoot, "HeuristicLib.Experimental", includeMain: true);
        var declaredProbe = CSharpSyntaxTree.ParseText(
            """
            using HEAL.HeuristicLib.Configuration;
            namespace HEAL.HeuristicLib.Composition;
            [Configuration("Probe.Declared")]
            internal sealed class DeclaredProbe<[ConfigurationChoice("Mode")] TMode>([ConfigurationArgument("Size")] int size);
            """,
            SourceParseOptions,
            Path.Combine(repositoryRoot, ExperimentalRoot, "Operators", "Composition", "DeclaredProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var hostingProbe = CSharpSyntaxTree.ParseText(
            "using HEAL.HeuristicLib.Configuration; namespace HEAL.HeuristicLib.Composition; internal class HostingProbe { private ConfigurationCatalog? catalog; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, ExperimentalRoot, "Operators", "Composition", "HostingProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(declaredProbe, hostingProbe);

        ScanTree(compilation, declaredProbe, repositoryRoot).ShouldBeEmpty();
        ScanTree(compilation, hostingProbe, repositoryRoot)
            .ShouldBe(["src/HeuristicLib.Experimental/Operators/Composition/HostingProbe.cs | Content -> Configuration"]);
    }

    [Fact]
    public void SemanticCheck_KeepsDomainVocabularyAtTheBottom()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib; internal class DomainProbe { private HEAL.HeuristicLib.IOperator? candidateOperator; private string batchExecution = nameof(HEAL.HeuristicLib.Execution.BatchExecution); private HEAL.HeuristicLib.IProblem? problem; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Random", "DomainProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var delegateProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib; internal delegate HEAL.HeuristicLib.IOperator DomainFactory();",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Random", "DelegateProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe, delegateProbe);

        ScanTree(compilation, probe, repositoryRoot).ShouldBe(["src/HeuristicLib/Random/DomainProbe.cs | Domain -> Operators"]);
        ScanTree(compilation, delegateProbe, repositoryRoot).ShouldBe(["src/HeuristicLib/Random/DelegateProbe.cs | Domain -> Operators"]);
    }

    private static string[] FindViolations()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (main, mainTrees) = CreateMainCompilation(repositoryRoot);
        main.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString()).ShouldBeEmpty();
        var violations = mainTrees.SelectMany(tree => ScanTree(main, tree, repositoryRoot)).ToList();

        var (experimental, experimentalTrees) = CreateCompilation(repositoryRoot, "HeuristicLib.Experimental", includeMain: true);
        experimental.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString()).ShouldBeEmpty();
        violations.AddRange(experimentalTrees.SelectMany(tree => ScanTree(experimental, tree, repositoryRoot)));

        return [.. violations.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<string> ScanTree(CSharpCompilation compilation, SyntaxTree tree, string repositoryRoot)
    {
        var path = Path.GetRelativePath(repositoryRoot, tree.FilePath).Replace('\\', '/');
        var root = tree.GetRoot();
        var model = compilation.GetSemanticModel(tree);
        var projectPath = ProjectPath(path);
        var sourceFolder = SourceFolders.Of(projectPath);
        var sourceKind = sourceFolder?.Kind;
        var shared = sourceFolder is { Shared: true };
        var found = new HashSet<string>(StringComparer.Ordinal);
        if (sourceFolder is null && projectPath != "Properties/AssemblyInfo.cs")
            found.Add($"{path} | Unclassified");

        foreach (var node in root.DescendantNodes())
        {
            if (node is not (SimpleNameSyntax or BaseObjectCreationExpressionSyntax or UsingDirectiveSyntax))
                continue;

            var symbol = model.GetSymbolInfo(node).Symbol;
            if (symbol is null && node is UsingDirectiveSyntax usingDirective && usingDirective.Name is not null)
                symbol = model.GetSymbolInfo(usingDirective.Name).Symbol;
            if (symbol is null)
                continue;

            var targetType = symbol as INamedTypeSymbol ?? symbol.ContainingType;
            var targetKind = targetType is null ? null : Folder(targetType)?.Kind;

            if (sourceKind is "Vocabulary" or "Content" or "Observation" or "Execution" or "Declarations" or "RunHosting" or "Configuration" &&
                targetKind == "Analysis")
                found.Add($"{path} | {sourceKind} -> Analysis");

            // Configuration hosting and run hosting are independent modules of L4, so run hosting is checked like a lower layer.
            if (sourceKind is "Vocabulary" or "Content" or "Observation" or "Execution" or "Declarations" or "RunHosting" &&
                targetType is not null && IsConfigurationHosting(targetType))
                found.Add($"{path} | {sourceKind} -> Configuration");

            if (sourceKind == "Configuration" && targetType is not null && IsRunHosting(targetType))
                found.Add($"{path} | Configuration -> RunHosting");

            var observing = sourceKind is "Analysis" or "Observation";
            if (shared && ChoiceNamespace(symbol as INamespaceSymbol, targetType) is { } choice && !(observing && choice == "Analysis") &&
                !(sourceKind == "Analysis" && targetType is not null && IsStoredValue(targetType)))
                found.Add($"{path} | Shared -> {choice}");

            // Counters and timers share the main namespace, but nothing that every program shares may depend on them.
            if (shared && !observing && targetKind == "Observation")
                found.Add($"{path} | Shared -> Observation");

            if (targetType is not null && IsDomainReference(node, model, targetType))
                found.Add($"{path} | Domain -> {Concept(targetType)}");

            if (sourceKind == "RunHosting" && targetType is { TypeKind: TypeKind.Class, IsAbstract: false } && IsLibrary(targetType) &&
                targetType.AllInterfaces.Any(@interface => @interface.Name == "IAlgorithm"))
                found.Add($"{path} | RunHosting -> ConcreteAlgorithm");

            if (path.StartsWith(MainRoot, StringComparison.Ordinal) && targetType is not null &&
                targetType.Locations.Any(location => location.IsInSource &&
                    location.SourceTree?.FilePath.Replace('\\', '/').Contains(ExperimentalRoot, StringComparison.Ordinal) == true))
                found.Add($"{path} | Main -> Experimental");

            if (IsResolutionInternal(symbol, targetType) &&
                sourceKind != "RunHosting" &&
                !path.StartsWith(MainRoot + "Execution/ResolutionScope.", StringComparison.Ordinal) &&
                !path.StartsWith(MainRoot + "Execution/RunResults.", StringComparison.Ordinal))
                found.Add($"{path} | OutsideExecution -> ResolutionInternal");

            if (IsRunInternal(symbol, targetType) &&
                !(path.StartsWith(MainRoot, StringComparison.Ordinal) && sourceKind == "RunHosting"))
                found.Add($"{path} | OutsideHosting -> RunInternal");
        }

        return found;
    }

    // The path of a file below its project, or an empty string for a file that is not source of either library.
    private static string ProjectPath(string path)
    {
        foreach (var root in new[] { MainRoot, ExperimentalRoot })
            if (path.IndexOf(root, StringComparison.Ordinal) is >= 0 and var start)
                return path[(start + root.Length)..];
        return string.Empty;
    }

    // Most concepts share a namespace with others, so a type's folder names its concept. Experimental references the main
    // library as metadata, which has no folders of its own, so look up the folder in the main source.
    private static SourceFolder? Folder(INamedTypeSymbol type)
    {
        type = Outermost(type).OriginalDefinition;
        var files = SourceFiles(type);
        if (files.Length == 0 && type.ContainingAssembly?.Name == "HEAL.HeuristicLib")
        {
            var source = MainSource.Value.GetTypeByMetadataName($"{type.ContainingNamespace.ToDisplayString()}.{type.MetadataName}");
            files = source is null ? [] : SourceFiles(source);
        }

        return files.Length > 0 ? SourceFolders.Of(ProjectPath(files[0])) : null;
    }

    private static bool IsLibrary(INamedTypeSymbol type) => Folder(type) is not null;

    // Domain vocabulary (L0) references only domain vocabulary. Classified by folder and name, because problems, search
    // spaces and Execution also hold types of higher layers. Representations are concrete content apart from their search
    // space base class.
    private static bool IsDomainReference(SyntaxNode node, SemanticModel model, INamedTypeSymbol targetType)
    {
        var declaration = node.Ancestors().LastOrDefault(ancestor => ancestor is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax);
        return declaration is not null && model.GetDeclaredSymbol(declaration) is INamedTypeSymbol sourceType &&
               IsDomain(sourceType) && IsLibrary(targetType) && !IsDomain(targetType);
    }

    private static bool IsDomain(INamedTypeSymbol type)
    {
        type = Outermost(type);
        return Folder(type) switch
        {
            { Kind: "Vocabulary" } => type.Name is not "SearchSpaceCompatibility",
            { Path: "Execution" } => type.Name is "BatchExecution",
            { Path: "Problems" } => type.Name is "IProblem",
            { Path: "Problems/BaseClasses" } => type.Name is "Problem" or "SingleSolutionProblem",
            { Path: "Representations/BaseClasses" } => type.Name is "SearchSpace",
            _ => false,
        };
    }

    // The namespace of a choice that a type or directive brings into a shared file, without the root namespace.
    private static string? ChoiceNamespace(INamespaceSymbol? imported, INamedTypeSymbol? type)
    {
        var ns = (imported ?? type?.ContainingNamespace)?.ToDisplayString() ?? string.Empty;
        if (!ns.StartsWith("HEAL.HeuristicLib.", StringComparison.Ordinal) || SharedNamespaces.Contains(ns))
            return null;
        // The configuration attributes share their namespace with hosting, so only hosting types are a violation.
        if (ns == "HEAL.HeuristicLib.Configuration" && (type is null || !IsConfigurationHosting(type)))
            return null;
        return ns["HEAL.HeuristicLib.".Length..];
    }

    // The composition-model attributes share the Configuration namespace with hosting, so its types are classified by their folders.
    private static bool IsConfigurationHosting(INamedTypeSymbol type) => Folder(type)?.Kind == "Configuration";

    // The two hosting types that published results need, to hold and to create the stored form of a value.
    private static bool IsStoredValue(INamedTypeSymbol type)
    {
        type = Outermost(type);
        return IsConfigurationHosting(type) && type.MetadataName is ("ConfigurationValue" or "IConfigurationValueConverter`1");
    }

    private static string[] SourceFiles(INamedTypeSymbol type)
    {
        return [.. type.Locations.Select(location => location.SourceTree?.FilePath.Replace('\\', '/')).OfType<string>()];
    }

    // Run hosting shares the main namespace with lower layers, so its types are classified by their folders.
    private static bool IsRunHosting(INamedTypeSymbol type) => Folder(type)?.Kind == "RunHosting";

    private static INamedTypeSymbol Outermost(INamedTypeSymbol type)
    {
        while (type.ContainingType is { } containing)
            type = containing;
        return type;
    }

    // The concept a type belongs to: its namespace, or its folder for the main namespace.
    private static string Concept(INamedTypeSymbol type)
    {
        var folder = Folder(type)!;
        return folder.Namespace.Length > 0 ? folder.Namespace : folder.Path;
    }

    private static bool IsResolutionInternal(ISymbol symbol, INamedTypeSymbol? type)
    {
        if (type is null)
            return false;
        type = Outermost(type);
        return type.ContainingNamespace.ToDisplayString() == "HEAL.HeuristicLib.Execution" &&
               type.Name is ("ResolutionScope" or "RunResults") &&
               (symbol.DeclaredAccessibility == Accessibility.Internal || type.DeclaredAccessibility == Accessibility.Internal);
    }

    private static bool IsRunInternal(ISymbol symbol, INamedTypeSymbol? type) =>
        type?.Name.StartsWith("AlgorithmRun", StringComparison.Ordinal) == true &&
        symbol.Name is "CancelAsync" &&
        symbol.DeclaredAccessibility == Accessibility.Internal;
}
