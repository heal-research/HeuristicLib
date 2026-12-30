using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Algorithms;

public sealed class AlgorithmOracleTests
{
    // A5/A6: only elitist GA and plus ES promise retention; comma and zero elites are not asserted.
    [Theory]
    [InlineData("GeneticAlgorithm")]
    [InlineData("EvolutionStrategy.Plus")]
    public void ElitistReplacement_BestNeverWorsens(string name)
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        IIterativeAlgorithm<RealVector, PopulationState<RealVector>> algorithm = name == "GeneticAlgorithm"
            ? AlgorithmTrial.Genetic(problem.SearchSpace)
            : AlgorithmTrial.Strategy(problem.SearchSpace, EvolutionStrategyType.Plus);
        var best = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).AsEnumerable()
            .Select(state => state.Population.EvaluatedCandidates.Min(member => member.ObjectiveVector[0])).ToArray();
        best.Length.ShouldBeGreaterThan(1);
        foreach (var (previous, next) in best.Zip(best.Skip(1)))
            next.ShouldBeLessThanOrEqualTo(previous);
    }

    // A7: TryFindImprovement rejects equal objective values; only the generated initial state is exempt from comparison.
    [Theory]
    [InlineData(LocalSearchDirection.FirstImprovement)]
    [InlineData(LocalSearchDirection.BestImprovement)]
    public void HillClimber_YieldsStrictImprovements(LocalSearchDirection direction)
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        var algorithm = (AlgorithmTrial.Climber(problem.SearchSpace) with { Direction = direction }).TerminatedAfterIterations(5);
        var values = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).AsEnumerable()
            .Select(state => state.EvaluatedCandidate.ObjectiveVector[0]).ToArray();
        values.Length.ShouldBeGreaterThan(1);
        foreach (var (previous, next) in values.Zip(values.Skip(1)))
            next.ShouldBeLessThan(previous);
    }

    [Theory]
    [InlineData("GeneticAlgorithm")]
    [InlineData("HillClimber")]
    public void NegationAndDirectionReversal_PreserveVisitedCandidates(string name)
    {
        var sphere = new SphereFunction(3);
        var space = new BoundedRealVectorSearchSpace(3, sphere.Min, sphere.Max);
        var minimize = new FuncProblem<RealVector, BoundedRealVectorSearchSpace>(sphere.Evaluate, space, SingleObjective.Minimize);
        var maximize = new FuncProblem<RealVector, BoundedRealVectorSearchSpace>(x => -sphere.Evaluate(x), space, SingleObjective.Maximize);
        RealVector[][] Visit(FuncProblem<RealVector, BoundedRealVectorSearchSpace> problem) => name == "GeneticAlgorithm"
            ? AlgorithmTrial.Genetic(space).RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).AsEnumerable()
                .Select(state => state.Population.Candidates.ToArray()).ToArray()
            : AlgorithmTrial.Climber(space).TerminatedAfterIterations(5).RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).AsEnumerable()
                .Select(state => new[] { state.EvaluatedCandidate.Candidate }).ToArray();
        var first = Visit(minimize);
        var second = Visit(maximize);
        first.Length.ShouldBeGreaterThan(1);
        second.Length.ShouldBe(first.Length);
        for (var i = 0; i < first.Length; i++)
            second[i].ShouldBe(first[i]);
    }

    [Theory]
    // Seed 42: observed 0.00025707343863578207; threshold > 10x.
    [InlineData("GeneticAlgorithm", 0.003)]
    // Seed 42: observed 4.085259306897277e-16; threshold > 10x.
    [InlineData("EvolutionStrategy.Plus", 1e-11)]
    // Seed 42: observed 0.012314946586662979; threshold > 10x.
    [InlineData("HillClimber", 0.5)]
    public void Sphere_FixedBudgetApproachesOptimum(string name, double threshold)
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        double best;
        if (name == "HillClimber")
            best = (AlgorithmTrial.Climber(problem.SearchSpace) with
            {
                Neighborhood = new GaussianMutator(1.0, 1).Sampled(128),
                BatchSize = 128,
                Direction = LocalSearchDirection.BestImprovement
            })
                .TerminatedAfterIterations(100)
                .RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).EvaluatedCandidate.ObjectiveVector[0];
        else
        {
            var strategy = EvolutionStrategyType.Plus;
            IIterativeAlgorithm<RealVector, PopulationState<RealVector>> algorithm = name == "GeneticAlgorithm"
                ? AlgorithmTrial.Genetic(problem.SearchSpace) with { PopulationSize = 16, MaximumGenerations = 100 }
                : AlgorithmTrial.Strategy(problem.SearchSpace, strategy)
                    with
                { PopulationSize = 16, NumberOfOffspring = 24, MaximumGenerations = 100 };
            best = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
                .Population.EvaluatedCandidates.Min(member => member.ObjectiveVector[0]);
        }
        best.ShouldBeLessThan(threshold);
    }

    [Fact]
    public void Nsga2_FixedBudgetApproachesZdt1Front()
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(5));
        var algorithm = AlgorithmTrial.Nsga2(problem.SearchSpace) with { PopulationSize = 24, MaximumGenerations = 60 };
        var population = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).Population.EvaluatedCandidates;
        // Independently filter nondominated points. This does not trust NSGA2's replacement/front bookkeeping.
        var front = population.Where(point => !population.Any(other =>
            other.ObjectiveVector[0] <= point.ObjectiveVector[0] && other.ObjectiveVector[1] <= point.ObjectiveVector[1]
            && (other.ObjectiveVector[0] < point.ObjectiveVector[0] || other.ObjectiveVector[1] < point.ObjectiveVector[1]))).ToArray();
        front.ShouldNotBeEmpty();
        // Vertical distance to the documented ZDT1 front at each f1 (an upper bound on Euclidean distance).
        var distance = front.Average(point => Math.Abs(point.ObjectiveVector[1] - (1 - Math.Sqrt(point.ObjectiveVector[0]))));
        // Seed 42, 24 members, 60 generations: observed 0.003100649244528452; threshold > 10x.
        distance.ShouldBeLessThan(0.1);
    }
}
