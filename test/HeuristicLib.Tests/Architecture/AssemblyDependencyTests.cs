using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace HEAL.HeuristicLib.Tests.Architecture;

public sealed class AssemblyDependencyTests
{
    [Fact]
    public void Main_DoesNotReferenceExperimental()
    {
        // Assembly references are a property of the compiled assembly, so read them from its metadata.
        typeof(Algorithm<,,,,>).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .ShouldNotContain("HEAL.HeuristicLib.Experimental");
    }

    // Adding a namespace is a deliberate act, so each one is listed. Its folder is the first source folder, or "Core" for
    // the main namespace, and only the namespaces with a dot have a second level.
    private static readonly string[] Namespaces =
    [
        "",
        "Algorithms",
        "Analysis",
        "BoolVectors",
        "CompositeCandidates",
        "Composition",
        "Configuration",
        "Decoding",
        "DynamicProblems",
        "EmptyGenotypes",
        "Evolutionary",
        "Execution",
        "Experiments",
        "IntegerVectors",
        "Interop.RoarNet",
        "Interop.TreeSearchLib",
        "LocalSearch",
        "MachineLearning",
        "MachineLearning.Legacy",
        "MetaOptimization",
        "Numerics",
        "Numerics.AutomaticDifferentiation",
        "Numerics.LeastSquares",
        "Operators",
        "PartialProblems",
        "Permutations",
        "Problems",
        "QuadraticAssignment",
        "Random",
        "RealVectors",
        "Representations",
        "SymbolicRegression",
        "SymbolicRegression.Legacy",
        "TestFunctions",
        "TestFunctions.BBoB",
        "TravelingSalesman",
    ];

    [Fact]
    public void SourceFolders_MatchDeclaredNamespaces()
    {
        var repositoryRoot = FindRepositoryRoot();
        var mismatches = new List<string>();
        foreach (var project in new[] { "HeuristicLib", "HeuristicLib.Experimental" })
        {
            var sourceRoot = Path.Combine(repositoryRoot, "src", project);
            var (_, trees) = SourceCompilation.CreateCompilation(repositoryRoot, project, includeMain: project != "HeuristicLib");
            mismatches.AddRange(trees.SelectMany(tree => FolderMismatches(sourceRoot, tree)));
        }

        mismatches.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Core/Objectives/Probe.cs", "namespace HEAL.HeuristicLib; class Probe;", true)]
    [InlineData("RealVectors/Mutators/Probe.cs", "namespace HEAL.HeuristicLib.RealVectors; class Probe;", true)]
    [InlineData("TestFunctions/BBoB/Probe.cs", "namespace HEAL.HeuristicLib.TestFunctions.BBoB; class Probe;", true)]
    [InlineData("Properties/AssemblyInfo.cs", "[assembly: System.CLSCompliant(false)]", true)]
    [InlineData("Probe.cs", "namespace HEAL.HeuristicLib; class Probe;", false)]
    [InlineData("Probe.cs", "global using System.Text;", false)]
    [InlineData("Gadgets/Probe.cs", "global using System.Text;", false)]
    [InlineData("Properties/Probe.cs", "namespace HEAL.HeuristicLib; class Probe;", false)]
    [InlineData("TestFunctions/BBoB/Probe.cs", "namespace HEAL.HeuristicLib.TestFunctions; class Probe;", false)]
    [InlineData("TestFunctions/Probe.cs", "namespace HEAL.HeuristicLib.TestFunctions.BBoB; class Probe;", false)]
    [InlineData("Interop/Probe.cs", "namespace HEAL.HeuristicLib.Interop; class Probe;", false)]
    [InlineData("Core/Probe.cs", "namespace HEAL.HeuristicLib.Operators; class Probe;", false)]
    [InlineData("Operators/Probe.cs", "namespace HEAL.HeuristicLib; class Probe;", false)]
    [InlineData("RealVectorsExtra/Probe.cs", "namespace HEAL.HeuristicLib.RealVectors; class Probe;", false)]
    [InlineData("Gadgets/Probe.cs", "namespace HEAL.HeuristicLib.Gadgets; class Probe;", false)]
    [InlineData("RealVectors/Mutators/Probe.cs", "namespace HEAL.HeuristicLib.RealVectors.Mutators; class Probe;", false)]
    [InlineData("Core/Probe.cs", "class Probe;", false)]
    [InlineData("Core/Probe.cs", "delegate void Probe();", false)]
    public void SourceFolderCheck_ReportsAMisplacedFile(string file, string source, bool matches)
    {
        var sourceRoot = Path.Combine(FindRepositoryRoot(), "src", "HeuristicLib");
        var tree = CSharpSyntaxTree.ParseText(source, SourceCompilation.SourceParseOptions, Path.Combine(sourceRoot, file),
            cancellationToken: TestContext.Current.CancellationToken);

        FolderMismatches(sourceRoot, tree).Any().ShouldBe(!matches);
    }

    private static string? ConceptOf(string declared) =>
        declared.StartsWith("HEAL.HeuristicLib.", StringComparison.Ordinal) ? declared["HEAL.HeuristicLib.".Length..] : null;

    private static IEnumerable<string> FolderMismatches(string sourceRoot, SyntaxTree tree)
    {
        var path = Path.GetRelativePath(sourceRoot, tree.FilePath).Replace('\\', '/');
        // The deepest listed folder decides, so a file in TestFunctions/BBoB must not declare TestFunctions.
        var expected = Namespaces
            .Where(name => path.StartsWith((name.Length == 0 ? "Core" : name.Replace('.', '/')) + "/", StringComparison.Ordinal))
            .MaxBy(name => name.Length);
        if (expected is null && path != "Properties/AssemblyInfo.cs")
            yield return $"{path}: folder is not listed";

        var declarations = tree.GetRoot().DescendantNodes()
            .Where(node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax && node.Parent is not TypeDeclarationSyntax);
        foreach (var declaration in declarations)
        {
            var declared = string.Join('.', declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse()
                .Select(ancestor => ancestor.Name.ToString()));
            var name = declared == "HEAL.HeuristicLib" ? string.Empty : ConceptOf(declared);
            if (name is null || !Namespaces.Contains(name))
                yield return $"{path}: namespace '{declared}' is not listed";
            else if (name != expected)
                yield return $"{path}: folder does not match namespace '{declared}'";
        }
    }

    [Fact]
    public void MainAssembly_OwnsStableBoundaryTypesOnly()
    {
        // Assembly membership is a property of the compiled assembly, so look the types up by name in its metadata.
        var main = typeof(GeneticAlgorithm<>).Assembly;

        main.GetType("HEAL.HeuristicLib.SymbolicRegression.SymbolicRegressionProblem").ShouldNotBeNull();
        main.GetType("HEAL.HeuristicLib.Evolutionary.NSGA2`1").ShouldNotBeNull();
        main.GetType("HEAL.HeuristicLib.Evolutionary.AlpsGeneticAlgorithm`1").ShouldNotBeNull();
        main.GetType("HEAL.HeuristicLib.QuadraticAssignment.QuadraticAssignmentProblem").ShouldNotBeNull();
        main.GetType("HEAL.HeuristicLib.Evolutionary.PopulationSimilarityExtensions").ShouldBeNull();
        main.GetType("HEAL.HeuristicLib.ISubencodingComparable`1").ShouldBeNull();
        main.GetType("HEAL.HeuristicLib.ISolutionLayout`1").ShouldBeNull();
    }

    [Fact]
    public void ModernSourceTestsAndUserDocumentation_DoNotUseLegacyDataNamespace()
    {
        var repositoryRoot = FindRepositoryRoot();
        var roots = new[]
        {
            Path.Combine(repositoryRoot, "src", "HeuristicLib"),
            Path.Combine(repositoryRoot, "test", "HeuristicLib.Tests"),
            Path.Combine(repositoryRoot, "test", "HeuristicLib.Tests.ApiUsageSpecs"),
            Path.Combine(repositoryRoot, "docs", "guide"),
            Path.Combine(repositoryRoot, "docs", "examples"),
            Path.Combine(repositoryRoot, "samples"),
            Path.Combine(repositoryRoot, "python-samples")
        };

        var files = roots.SelectMany(root => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            .Append(Path.Combine(repositoryRoot, "README.md"))
            .Where(path => Path.GetExtension(path) is ".cs" or ".md");

        var legacyNamespace = string.Concat("Data", "Analysis");
        files.Where(path => File.ReadAllText(path).Contains(legacyNamespace, StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(repositoryRoot, path))
            .ShouldBeEmpty();
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HEAL.HeuristicLib.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
