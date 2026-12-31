#region configuration-example-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
#endregion configuration-example-imports
using System.Globalization;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

public sealed class ExampleDocumentationSpecs
{
    [Fact]
    public async Task TheExampleProgramPrintsTheQuotedChoicesAndReproducesItsRun()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region configuration-example-discover
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

        var problem = new TestFunctionProblem(new SphereFunction(4));
        var searchType = typeof(IAlgorithm<RealVector, PopulationState<RealVector>>);
        var execution =
            ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

        var algorithms = catalog.FindCompatible(searchType, execution)
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
            .Select(match => match.Description.Id);
        Console.WriteLine($"Algorithms: {string.Join(", ", algorithms)}");
        #endregion configuration-example-discover

        #region configuration-example-describe
        var description = catalog.Describe("GeneticAlgorithm").Bind(searchType);
        var required = description.Parameters.Values
            .Where(input => input.IsRequired)
            .Select(input => input.Name);
        Console.WriteLine($"Required inputs: {string.Join(", ", required)}");
        #endregion configuration-example-describe

        #region configuration-example-choose
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));

        var mutators = catalog.FindCompatible(draft, "Mutator", searchType, execution)
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible);
        Console.WriteLine("Mutators:");
        foreach (var match in mutators)
        {
            Console.WriteLine($"  {match.Description.Id}: {match.Compatibility}");
        }
        #endregion configuration-example-choose

        #region configuration-example-configure
        draft = draft
            .WithParameterValue("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator"))
            .WithParameterValue("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover"))
            .WithParameterValue("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator"))
            .WithParameterValue("MaximumGenerations", 200);

        foreach (var diagnostic in catalog.CheckBuild(draft, searchType).Diagnostics)
        {
            Console.WriteLine(diagnostic);
        }
        #endregion configuration-example-configure

        #region configuration-example-complete
        draft = draft
            .WithParameterValue("Mutator.Positions", 1)
            .WithParameterValue("Mutator.MutationStrength", 0.1);

        catalog.CheckBuild(draft, searchType).ThrowIfInvalid();
        #endregion configuration-example-complete

        #region configuration-example-run
        var algorithm = catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(draft);

        var finalState = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1));
        var best = finalState.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
        Console.WriteLine($"Best objective: {best:F6}");
        #endregion configuration-example-run

        #region configuration-example-save
        await File.WriteAllTextAsync("sphere-search.json", ConfigurationJson.Write(catalog.Export(algorithm)));

        var saved = ConfigurationJson.Read(await File.ReadAllTextAsync("sphere-search.json"));
        var restored = catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(saved);

        var rerun = await restored.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1));
        var rerunBest = rerun.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
        Console.WriteLine($"Best objective after reload: {rerunBest:F6}");
        #endregion configuration-example-save
#pragma warning restore xUnit1051

        // The page quotes the first eight lines. It describes the two runs without quoting their value.
        PrintedOutput.Lines().ShouldBe([
            "Algorithms: AlgorithmDurationBudgetAlgorithm, CountedAlgorithm, CycleAlgorithm, EvolutionStrategy, "
                + "GSEMO, GeneticAlgorithm, NSGA2, NamedAlgorithm, ObservedAlgorithm, OperatorCountBudgetAlgorithm, "
                + "OperatorDurationBudgetAlgorithm, PipelineAlgorithm, SharingAlgorithm, StateTerminatedAlgorithm, TimedAlgorithm",
            "Required inputs: Creator, Crossover, Mutator",
            "Mutators:",
            "  BestOfOperator: Conditional",
            "  ChoosePerInvocationOperator: Conditional",
            "  ChoosePerItemOperator: Conditional",
            "  ConditionalOperator: Conditional",
            "  CountedOperator: Conditional",
            "  CreationMutator: Conditional",
            "  CrossoverMutator: Conditional",
            "  CycleOperator: Conditional",
            "  ImprovementCheckingOperator: Conditional",
            "  IteratedOperator: Conditional",
            "  MutatedOperator: Conditional",
            "  NamedOperator: Conditional",
            "  NoChangeOperator: Compatible",
            "  ObservedOperator: Conditional",
            "  PipelineOperator: Conditional",
            "  RealVector.BreederGeneticAlgorithmMutator: Compatible",
            "  RealVector.GaussianMutator: Compatible",
            "  RealVector.NonUniformMutator: Compatible",
            "  RealVector.PolynomialMutator: Compatible",
            "  RealVector.UniformMutator: Compatible",
            "  RefinedOperator: Conditional",
            "  RefinementMutator: Conditional",
            "  RetryOperator: Conditional",
            "  TimedOperator: Conditional",
            "  TriggeredOperator: Conditional",
            "root.Mutator.Positions: missing required setting.",
            "root.Mutator.MutationStrength: missing required setting.",
            $"Best objective: {best:F6}",
            $"Best objective after reload: {best:F6}"
        ]);
        rerunBest.ShouldBe(best);
        // The page calls the result close to the optimum of zero. A random start in [-5.12, 5.12]^4 averages 35.
        best.ShouldBeLessThan(0.1);

        // The page states that the listed algorithms are conditional: none is confirmed before its children are chosen.
        catalog.FindCompatible(searchType, execution)
            .ShouldNotContain(match => match.Compatibility == ConfigurationCompatibility.Compatible);

        // The page states that the file records defaults the draft left out, next to the chosen generation limit.
        saved.GetParameterValue("PopulationSize")
            .ShouldBe(new ConfigurationValue.Integer(GeneticAlgorithmDefaults.PopulationSize));
        saved.GetParameterValue("Selector").ShouldBeOfType<ConfigurationDefinition>()
            .Type.ShouldBe("TournamentSelector");
        saved.GetParameterValue("MaximumGenerations").ShouldBe(new ConfigurationValue.Integer(200));
    }
}
