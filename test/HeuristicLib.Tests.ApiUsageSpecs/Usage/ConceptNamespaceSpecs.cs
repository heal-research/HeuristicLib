using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.SymbolicRegression;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.TravelingSalesman;
using IntegerCreator = HEAL.HeuristicLib.IntegerVectors.UniformDistributedCreator;
using RealCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Usage;

public sealed class ConceptNamespaceSpecs
{
    [Fact]
    public void CandidateNamespaces_ExposeCandidatesSearchSpacesAndOperators()
    {
        new PermutationSearchSpace(3).Contains(new Permutation(0, 1, 2)).ShouldBeTrue();
        new BoundedRealVectorSearchSpace(2, -1.0, 1.0).Contains(new RealVector(0.0, 0.5)).ShouldBeTrue();
        new IntegerVectorSearchSpace(2, -1, 1).Contains(new IntegerVector(0, 1)).ShouldBeTrue();
        new BoolVectorSearchSpace(2).Contains(new BoolVector(true, false)).ShouldBeTrue();

        new RandomPermutationCreator().ShouldNotBeNull();
        new RealCreator().ShouldNotBeNull();
        new IntegerCreator().ShouldNotBeNull();
    }

    [Fact]
    public void SymbolicExpressionNamespace_OwnsAuthoringExecutionFormattingAndMetrics()
    {
        var expression = InfixExpressionParser.Parse("x + 1");

        var result = new double[1];
        expression.Evaluate([2.0], result, observationCount: 1);
        result[0].ShouldBe(3.0);
        expression.ToInfixString().ShouldNotBeNullOrEmpty();
        ExpressionMetrics.Length.Evaluate(expression).ShouldBeGreaterThan(0.0);
    }

    [Fact]
    public async Task TravelingSalesmanFlow_UsesTheProblemAndPermutationNamespaces()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = GeneticAlgorithm.For(problem, populationSize: 8, maximumGenerations: 1);

        var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        result.Population.EvaluatedCandidates.Count.ShouldBe(8);
    }

    [Fact]
    public async Task Nsga2Flow_UsesTheAlgorithmNamespaceAndObjectivePolicy()
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(4));
        var algorithm = NSGA2.Create(
            new RealCreator(problem.SearchSpace),
            new SimulatedBinaryCrossover(),
            new PolynomialMutator(),
            populationSize: 8,
            maximumGenerations: 1);

        var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        result.Population.EvaluatedCandidates.Count.ShouldBe(8);
        result.Population.EvaluatedCandidates.All(candidate => candidate.ObjectiveVector.Count == 2).ShouldBeTrue();
    }
}
