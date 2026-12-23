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

    // The kind of a source file follows its folder below either project, and the longest listed folder wins. A file in a
    // folder that is not listed is a violation, so a new folder is classified deliberately.
    private static readonly (string Folder, string Kind)[] FolderKinds =
    [
        ("Algorithms", "Content"),
        ("Analysis", "Analysis"),
        ("Analysis/Observation", "Observation"),
        ("BoolVectors", "Content"),
        ("CompositeCandidates", "Content"),
        ("Composition", "Content"),
        ("Configuration", "Configuration"),
        ("Configuration/Declarations", "Declarations"),
        ("Core/Algorithms", "Content"),
        ("Core/Analysis", "Analysis"),
        ("Core/Collections", "Vocabulary"),
        ("Core/ConfigurationNodes", "Execution"),
        ("Core/Numerics", "Vocabulary"),
        ("Core/Objectives", "Vocabulary"),
        ("Core/Observation", "Observation"),
        ("Core/Operators", "Content"),
        ("Core/Problems", "Content"),
        ("Core/Random", "Vocabulary"),
        ("Core/Runs", "RunHosting"),
        ("Core/SearchSpaces", "Vocabulary"),
        ("Decoding", "Content"),
        ("DynamicProblems", "Content"),
        ("DynamicProblems/Analysis", "Analysis"),
        ("EmptyGenotypes", "Content"),
        ("Evolutionary", "Content"),
        ("Evolutionary/Analysis", "Analysis"),
        ("Execution", "Execution"),
        ("Experiments", "RunHosting"),
        ("IntegerVectors", "Content"),
        ("Interop", "Content"),
        ("LocalSearch", "Content"),
        ("MachineLearning", "Content"),
        ("MetaOptimization", "Content"),
        ("Numerics", "Vocabulary"),
        ("Operators", "Content"),
        ("PartialProblems", "Content"),
        ("Permutations", "Content"),
        ("Problems", "Content"),
        ("Properties", "Assembly"),
        ("QuadraticAssignment", "Content"),
        ("Random", "Vocabulary"),
        ("RealVectors", "Content"),
        ("Representations", "Content"),
        ("SymbolicRegression", "Content"),
        ("TestFunctions", "Content"),
        ("TravelingSalesman", "Content"),
    ];

    // Main, the base class namespaces and Execution are what every program shares, so they depend on no choice. Only main
    // files about analysis and observation may use the Analysis base classes and the observations.
    private static readonly string[] SharedFolders = ["Core/", "Operators/", "Algorithms/", "Problems/", "Representations/", "Analysis/", "Random/", "Execution/"];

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
            ("Operators.IAdaptation", "Operators/Adaptation/"),
            ("Operators.Adaptation`1", "Operators/Adaptation/"),
            ("ScaleAdaptation", "Core/Operators/Adaptation/"),
            ("Operators.AdaptedScale", "Operators/Adaptation/"),
            ("OffsetAdaptation", "Core/Operators/Adaptation/"),
            ("Operators.AdaptedOffset", "Operators/Adaptation/"),
            ("CountAccumulator", "Core/Observation/"),
            ("DurationAccumulator", "Core/Observation/"),
            ("SearchConfigurationValidation", "Core/ConfigurationNodes/"),
            ("ValidationReport", "Core/ConfigurationNodes/"),
            ("Execution.ValidationContext", "Execution/"),
            ("ValidationDiagnostic", "Core/ConfigurationNodes/"),
            ("ValidationLocation", "Core/ConfigurationNodes/"),
            ("ValidationSegment", "Core/ConfigurationNodes/"),
            ("ValidationCodes", "Core/ConfigurationNodes/"),
            ("AlgorithmRun", "Core/Runs/"),
            ("AlgorithmRun`4", "Core/Runs/"),
            ("ExecutionStream`1", "Core/Runs/"),
            ("RunLifecycleState", "Core/Runs/"),
            ("Execution.BatchExecution", "Execution/Concurrency/"),
            ("ISubstitution", "Core/ConfigurationNodes/"),
            ("Execution.RunResults", "Execution/"),
            ("Execution.IRunResult", "Execution/"),
            ("RandomProfile", "Core/Random/"),
            ("Random.IRandomEngine", "Random/"),
            ("Random.IKeyCombiner", "Random/"),
            ("Operators.OperatorContractComposition", "Operators/"),
            ("Operators.OperatorContractVerification", "Operators/"),
            ("Evolutionary.CrowdingDistance", "Evolutionary/"),
            ("Analysis.AlgorithmObservation`2", "Analysis/Observation/Algorithms/"),
            ("Analysis.AlgorithmCallObservation`2", "Analysis/Observation/Algorithms/"),
            ("AlgorithmCallEvent", "Core/Observation/Algorithms/"),
            ("Analysis.AlgorithmSource`3", "Analysis/Observation/Algorithms/"),
            ("CountedAlgorithm`3", "Core/Observation/Algorithms/"),
            ("TimedAlgorithm`2", "Core/Observation/Algorithms/"),
            ("Analysis.ObservedAlgorithm`3", "Analysis/Observation/Algorithms/"),
            ("Analysis.ObservationSource`1", "Analysis/Observation/"),
            ("Analysis.InvocationSource`3", "Analysis/Observation/"),
            ("Analysis.IObservationReceiver`1", "Analysis/Observation/"),
            ("IClock", "Core/Observation/"),
            ("IClock`1", "Core/Observation/"),
            ("IClockReading", "Core/Observation/"),
            ("IClockReading`1", "Core/Observation/"),
            ("CounterClock", "Core/Observation/"),
            ("DurationClock", "Core/Observation/"),
            ("ElapsedClock", "Core/Observation/"),
            ("Clock", "Core/Observation/"),
            ("Counter", "Core/Observation/"),
            ("Duration", "Core/Observation/"),
            ("CountedOperator`2", "Core/Observation/"),
            ("TimedOperator`2", "Core/Observation/"),
            ("Analysis.ObservedOperator`3", "Analysis/Observation/"),
            ("Analysis.Analyzer`1", "Analysis/"),
            ("Analyzer", "Core/Analysis/"),
            ("StateTerminatedAlgorithm`2", "Core/Algorithms/"),
            ("AlgorithmDurationBudgetAlgorithm`2", "Core/Algorithms/"),
            ("OperatorCountBudgetAlgorithm`2", "Core/Observation/Algorithms/"),
            ("OperatorDurationBudgetAlgorithm`2", "Core/Observation/Algorithms/"),
            ("AnyTerminator`1", "Core/Operators/Terminators/"),
            ("AllTerminator`1", "Core/Operators/Terminators/"),
            ("ISearchState", "Core/Algorithms/"),
            ("Algorithms.SearchState", "Algorithms/"),
            ("TraceAnalyzer`2", "Core/Analysis/"),
            ("Experiments.ExperimentRun`5", "Experiments/"),
            ("Configuration.ConfigurationAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationOptionAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationChoiceAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationArgumentAttribute", "Configuration/Declarations/"),
            ("Configuration.ConfigurationConverterAttribute", "Configuration/"),
        ]);
    }

    [Fact]
    public void DynamicAnalysisTypes_BelongToTheExperimentalDynamicAnalysis()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateCompilation(repositoryRoot, "HeuristicLib.Experimental", includeMain: true);

        AssertPublicTypeLocations(compilation, repositoryRoot, ExperimentalRoot,
        [
            ("DynamicProblems.EpochClock`2", "DynamicProblems/Analysis/"),
            ("DynamicProblems.DynamicClocks", "DynamicProblems/Analysis/"),
            ("DynamicProblems.EpochWork", "DynamicProblems/Analysis/"),
            ("DynamicProblems.EpochWorkTrace", "DynamicProblems/Analysis/"),
            ("DynamicProblems.BestBeforeChangePerformanceAnalyzer`3", "DynamicProblems/Analysis/"),
            ("DynamicProblems.BestBeforeChangePerformanceEntry`1", "DynamicProblems/Analysis/"),
            ("DynamicProblems.BestBeforeChangePerformance`1", "DynamicProblems/Analysis/"),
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
            Path.Combine(repositoryRoot, MainRoot, "Operators", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        var violations = ScanTree(compilation, probe, repositoryRoot);
        violations.ShouldContain("src/HeuristicLib/Operators/LayerProbe.cs | Content -> Analysis");
        violations.ShouldContain("src/HeuristicLib/Operators/LayerProbe.cs | Content -> Configuration");
    }

    [Theory]
    [InlineData("Analysis/Observation", "Analysis", "Observation")]
    [InlineData("Analysis/Observation/Algorithms", "Analysis", "Observation")]
    [InlineData("Configuration", "Configuration", "Configuration")]
    [InlineData("Permutations", "Permutations", "Content")]
    [InlineData("Composition/Operators", "Composition", "Content")]
    [InlineData("Evolutionary/Selectors", "Evolutionary", "Content")]
    [InlineData("Operators/Mutators", "Operators", "Content")]
    [InlineData("Core/Operators", "Core", "Content")]
    [InlineData("Core/SearchSpaces", "Core", "Vocabulary")]
    [InlineData("Core/Observation", "Core", "Observation")]
    [InlineData("Core/Observation/Algorithms", "Core", "Observation")]
    [InlineData("Execution", "Execution", "Execution")]
    [InlineData("Core/ConfigurationNodes", "Core", "Execution")]
    [InlineData("Core/Runs", "Core", "RunHosting")]
    [InlineData("Experiments", "Experiments", "RunHosting")]
    public void SemanticCheck_KeepsContentObservationAndResolutionFreeOfAnalyzers(string folder, string concept, string kind)
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var declared = concept == "Core" ? "HEAL.HeuristicLib" : $"HEAL.HeuristicLib.{concept}";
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
            Path.Combine(repositoryRoot, MainRoot, "Composition", "Operators", "CountingProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var tracing = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Composition; internal class TracingProbe { private AggregateAnalyzer<int, int>? analyzer; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Composition", "Operators", "TracingProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(counting, tracing);

        ScanTree(compilation, counting, repositoryRoot).ShouldBeEmpty();
        ScanTree(compilation, tracing, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Composition/Operators/TracingProbe.cs | Content -> Analysis");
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
            Path.Combine(repositoryRoot, ExperimentalRoot, "DynamicProblems", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldContain("src/HeuristicLib.Experimental/DynamicProblems/LayerProbe.cs | Content -> Analysis");
    }

    [Theory]
    [InlineData("Core/Operators", "HEAL.HeuristicLib.RealVectors.RealVector", "RealVectors")]
    [InlineData("Core/SearchSpaces", "HEAL.HeuristicLib.TestFunctions.ITestFunction", "TestFunctions")]
    [InlineData("Core/Runs", "HEAL.HeuristicLib.Experiments.ExperimentTrialException", "Experiments")]
    [InlineData("Operators", "HEAL.HeuristicLib.Composition.NamedOperator<int, int>", "Composition")]
    [InlineData("Algorithms", "HEAL.HeuristicLib.Evolutionary.GeneticAlgorithm<int>", "Evolutionary")]
    [InlineData("Problems", "HEAL.HeuristicLib.Permutations.Permutation", "Permutations")]
    [InlineData("Representations", "HEAL.HeuristicLib.Analysis.IObservationReceiver<int>", "Analysis")]
    [InlineData("Representations", "HEAL.HeuristicLib.Counter", "Observation")]
    [InlineData("Core/Algorithms", "HEAL.HeuristicLib.CountAccumulator", "Observation")]
    [InlineData("Execution", "HEAL.HeuristicLib.Duration", "Observation")]
    [InlineData("Analysis", "HEAL.HeuristicLib.Evolutionary.GeneticAlgorithm<int>", "Evolutionary")]
    [InlineData("Analysis/Observation", "HEAL.HeuristicLib.Composition.NamedOperator<int, int>", "Composition")]
    [InlineData("Core/Analysis", "HEAL.HeuristicLib.Permutations.Permutation", "Permutations")]
    [InlineData("Random", "HEAL.HeuristicLib.RealVectors.RealVector", "RealVectors")]
    [InlineData("Core/Observation", "HEAL.HeuristicLib.RealVectors.RealVector", "RealVectors")]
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
            Path.Combine(repositoryRoot, MainRoot, "Core", "Operators", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldBe([$"src/HeuristicLib/Core/Operators/LayerProbe.cs | Shared -> {concept}"]);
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
            Path.Combine(repositoryRoot, MainRoot, "Operators", "SharedProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Gadgets")]
    [InlineData("Core")]
    [InlineData("Core/Gadgets")]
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
            Path.Combine(repositoryRoot, MainRoot, "Operators", "LayerProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        var violations = ScanTree(compilation, probe, repositoryRoot).ToArray();
        violations.ShouldContain("src/HeuristicLib/Operators/LayerProbe.cs | Content -> Analysis");
        violations.ShouldContain("src/HeuristicLib/Operators/LayerProbe.cs | Shared -> Analysis");
        violations.ShouldContain("src/HeuristicLib/Operators/LayerProbe.cs | OutsideExecution -> ResolutionInternal");
    }

    [Fact]
    public void SemanticCheck_DistinguishesConcreteAlgorithmsAndEncodings()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var hostProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class HostProbe { private HEAL.HeuristicLib.Evolutionary.GeneticAlgorithm<int>? algorithm; object Empty => new RunResults(TimeProvider.System); }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Core", "Runs", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var objectiveProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib; internal class ObjectiveProbe { private HEAL.HeuristicLib.Permutations.Permutation? order; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Core", "Objectives", "ObjectiveProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(hostProbe, objectiveProbe);

        ScanTree(compilation, hostProbe, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Core/Runs/HostProbe.cs | RunHosting -> ConcreteAlgorithm");
        ScanTree(compilation, hostProbe, repositoryRoot)
            .ShouldNotContain("src/HeuristicLib/Core/Runs/HostProbe.cs | OutsideExecution -> ResolutionInternal");
        ScanTree(compilation, objectiveProbe, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Core/Objectives/ObjectiveProbe.cs | Domain -> Permutations");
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
            Path.Combine(repositoryRoot, MainRoot, "Composition", "Operators", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldContain("src/HeuristicLib/Composition/Operators/HostProbe.cs | OutsideExecution -> ResolutionInternal");
    }

    [Theory]
    [InlineData("Execution")]
    [InlineData("Execution/Concurrency")]
    [InlineData("Core/ConfigurationNodes")]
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
            Path.Combine(repositoryRoot, MainRoot, "Composition", "Operators", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe);

        ScanTree(compilation, probe, repositoryRoot)
            .ShouldNotContain("src/HeuristicLib/Composition/Operators/HostProbe.cs | OutsideExecution -> ResolutionInternal");
    }

    [Fact]
    public void SemanticCheck_AllowsPublicExecutionTypesInHosting()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class HostProbe { private Substitution? substitution; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Core", "Runs", "HostProbe.cs"),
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
            Path.Combine(repositoryRoot, MainRoot, "Configuration", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var runProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Execution; internal class HostProbe { private HEAL.HeuristicLib.Configuration.ConfigurationCatalog? catalog; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Core", "Runs", "HostProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var experimentProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib.Experiments; internal class ExperimentProbe { private HEAL.HeuristicLib.Configuration.ConfigurationDocument? document; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Experiments", "ExperimentProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(configurationProbe, runProbe, experimentProbe);

        ScanTree(compilation, configurationProbe, repositoryRoot)
            .ShouldBe(["src/HeuristicLib/Configuration/HostProbe.cs | Configuration -> RunHosting"]);
        ScanTree(compilation, runProbe, repositoryRoot)
            .ShouldBe(
            [
                "src/HeuristicLib/Core/Runs/HostProbe.cs | RunHosting -> Configuration",
                "src/HeuristicLib/Core/Runs/HostProbe.cs | Shared -> Configuration",
            ], ignoreOrder: true);
        ScanTree(compilation, experimentProbe, repositoryRoot)
            .ShouldBe(["src/HeuristicLib/Experiments/ExperimentProbe.cs | RunHosting -> Configuration"]);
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
            Path.Combine(repositoryRoot, MainRoot, "Composition", "Operators", "DeclarationProbe.cs"),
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
            Path.Combine(repositoryRoot, MainRoot, "Composition", "Operators", $"HostingProbe{i}.cs"),
            cancellationToken: TestContext.Current.CancellationToken)).ToArray();
        compilation = compilation.AddSyntaxTrees(probes);

        probes.SelectMany(probe => ScanTree(compilation, probe, repositoryRoot))
            .ShouldBe(uses.Select((_, i) => $"src/HeuristicLib/Composition/Operators/HostingProbe{i}.cs | Content -> Configuration"));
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
            Path.Combine(repositoryRoot, ExperimentalRoot, "Composition", "Operators", "DeclaredProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var hostingProbe = CSharpSyntaxTree.ParseText(
            "using HEAL.HeuristicLib.Configuration; namespace HEAL.HeuristicLib.Composition; internal class HostingProbe { private ConfigurationCatalog? catalog; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, ExperimentalRoot, "Composition", "Operators", "HostingProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(declaredProbe, hostingProbe);

        ScanTree(compilation, declaredProbe, repositoryRoot).ShouldBeEmpty();
        ScanTree(compilation, hostingProbe, repositoryRoot)
            .ShouldBe(["src/HeuristicLib.Experimental/Composition/Operators/HostingProbe.cs | Content -> Configuration"]);
    }

    [Fact]
    public void SemanticCheck_KeepsDomainVocabularyAtTheBottom()
    {
        var repositoryRoot = FindRepositoryRoot();
        var (compilation, _) = CreateMainCompilation(repositoryRoot);
        var probe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib; internal class DomainProbe { private HEAL.HeuristicLib.IOperator? candidateOperator; private string batchExecution = nameof(HEAL.HeuristicLib.Execution.BatchExecution); private HEAL.HeuristicLib.IProblem? problem; }",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Core", "Random", "DomainProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        var delegateProbe = CSharpSyntaxTree.ParseText(
            "namespace HEAL.HeuristicLib; internal delegate HEAL.HeuristicLib.IOperator DomainFactory();",
            SourceParseOptions,
            Path.Combine(repositoryRoot, MainRoot, "Core", "Random", "DelegateProbe.cs"),
            cancellationToken: TestContext.Current.CancellationToken);
        compilation = compilation.AddSyntaxTrees(probe, delegateProbe);

        ScanTree(compilation, probe, repositoryRoot).ShouldBe(["src/HeuristicLib/Core/Random/DomainProbe.cs | Domain -> Operators"]);
        ScanTree(compilation, delegateProbe, repositoryRoot).ShouldBe(["src/HeuristicLib/Core/Random/DelegateProbe.cs | Domain -> Operators"]);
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
        var sourceFolder = ProjectFolderPath(path);
        var sourceKind = KindOfPath(sourceFolder);
        var shared = SharedFolders.Any(folder => sourceFolder.StartsWith(folder, StringComparison.Ordinal));
        var found = new HashSet<string>(StringComparer.Ordinal);
        if (sourceKind is null)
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
            var targetKind = targetType is null ? null : KindOfPath(Folder(targetType));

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
            if (shared && ChoiceNamespace(symbol as INamespaceSymbol, targetType) is { } choice && !(observing && choice == "Analysis"))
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
    private static string ProjectFolderPath(string path)
    {
        foreach (var root in new[] { MainRoot, ExperimentalRoot })
            if (path.IndexOf(root, StringComparison.Ordinal) is >= 0 and var start)
                return path[(start + root.Length)..];
        return string.Empty;
    }

    private static string? KindOfPath(string projectPath) =>
        FolderKinds.Where(entry => projectPath.StartsWith(entry.Folder + "/", StringComparison.Ordinal))
            .OrderByDescending(entry => entry.Folder.Length)
            .Select(entry => entry.Kind)
            .FirstOrDefault();

    // Most concepts share a namespace with others, so a type's folder names its concept. Experimental references the main
    // library as metadata, which has no folders of its own, so look up the folder in the main source.
    private static string Folder(INamedTypeSymbol type)
    {
        type = Outermost(type).OriginalDefinition;
        var files = SourceFiles(type);
        if (files.Length == 0 && type.ContainingAssembly?.Name == "HEAL.HeuristicLib")
        {
            var source = MainSource.Value.GetTypeByMetadataName($"{type.ContainingNamespace.ToDisplayString()}.{type.MetadataName}");
            files = source is null ? [] : SourceFiles(source);
        }

        return files.Length > 0 ? ProjectFolderPath(files[0]) : string.Empty;
    }

    private static bool IsLibrary(INamedTypeSymbol type) => Folder(type).Length > 0;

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
        var folder = Folder(type);
        return folder switch
        {
            _ when In(folder, "Core/SearchSpaces") => type.Name is not "SearchSpaceCompatibility",
            _ when In(folder, "Core/Objectives") || In(folder, "Core/Random") || In(folder, "Core/Collections") ||
                   In(folder, "Core/Numerics") || In(folder, "Numerics") || In(folder, "Random") => true,
            _ when In(folder, "Execution/Concurrency") => type.Name is "BatchExecution",
            _ when In(folder, "Core/Problems") => type.Name is "IProblem",
            _ when In(folder, "Problems") => type.Name is "Problem" or "SingleSolutionProblem",
            _ when In(folder, "Representations") => type.Name is "SearchSpace",
            _ => false,
        };
    }

    private static bool In(string path, string folder) => path.StartsWith(folder + "/", StringComparison.Ordinal);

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

    private static bool InNamespace(string ns, string concept) =>
        ns == "HEAL.HeuristicLib." + concept || ns.StartsWith("HEAL.HeuristicLib." + concept + ".", StringComparison.Ordinal);

    // The composition-model attributes share the Configuration namespace with hosting, so its types are classified by their folders.
    private static bool IsConfigurationHosting(INamedTypeSymbol type)
    {
        type = Outermost(type);
        return InNamespace(type.ContainingNamespace.ToDisplayString(), "Configuration") &&
               !In(Folder(type), "Configuration/Declarations");
    }

    private static string[] SourceFiles(INamedTypeSymbol type)
    {
        return [.. type.Locations.Select(location => location.SourceTree?.FilePath.Replace('\\', '/')).OfType<string>()];
    }

    // Run hosting shares the main namespace with lower layers, so its types are classified by their folders.
    private static bool IsRunHosting(INamedTypeSymbol type) => KindOfPath(Folder(type)) == "RunHosting";

    private static INamedTypeSymbol Outermost(INamedTypeSymbol type)
    {
        while (type.ContainingType is { } containing)
            type = containing;
        return type;
    }

    // The concept a type belongs to: the folder below Core for the main namespace, else the first folder.
    private static string Concept(INamedTypeSymbol type)
    {
        var segments = Folder(type).Split('/');
        return segments[0] == "Core" ? segments[1] : segments[0];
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
