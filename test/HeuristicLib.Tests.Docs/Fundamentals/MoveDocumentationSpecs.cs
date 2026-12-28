using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public sealed class MoveDocumentationSpecs
{
    private static readonly TravelingSalesmanProblem Problem = CreateProblem();

    [Fact]
    public void AHillClimberSearchesEveryNeighbor()
    {
        var problem = Problem;

        #region move-hill-climber
        var climber = HillClimber.For(problem, new InversionNeighborhood());
        #endregion move-hill-climber

        var final = climber
            .RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .EvaluatedCandidate;
        new InversionNeighborhood().ListMoves(final.Candidate)
            .Select(move => problem.Evaluate(
                move.Apply(final.Candidate), RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken)[0])
            .Min().ShouldBeGreaterThan(final.ObjectiveVector[0] - 1e-9);
    }

    [Fact]
    public void AHillClimberSearchesRandomNeighbors()
    {
        var problem = Problem;

        #region sampled-moves
        var climber = HillClimber.For(
            problem,
            mutator: new InversionMutator(),
            maxNeighbors: 500,
            batchSize: 50);
        #endregion sampled-moves

        var states = climber
            .RunStreaming(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .ToArray();
        states[^1].EvaluatedCandidate.ObjectiveVector[0].ShouldBeLessThan(states[0].EvaluatedCandidate.ObjectiveVector[0]);
    }

    [Fact]
    public void AClimbThatStartsInALocalOptimumKeepsItsStart()
    {
        var problem = Problem;
        var random = RandomNumberGenerator.Create(1);
        var cancellationToken = TestContext.Current.CancellationToken;
        var climber = HillClimber.For(problem, new InversionNeighborhood());
        var start = climber.RunToCompletion(problem, random, cancellationToken: cancellationToken);

        #region climb-from-start
        var improved = climber
            .RunStreaming(problem, random, start, cancellationToken)
            .LastOrDefault() ?? start;
        #endregion climb-from-start

        improved.ShouldBeSameAs(start);
        Should.Throw<InvalidOperationException>(() => climber.RunToCompletion(problem, random, start, cancellationToken));
    }

    [Fact]
    public void AGeneticAlgorithmUsesTheSameMutators()
    {
        var problem = Problem;

        #region move-mutator
        var genetic = GeneticAlgorithm.For(
            problem,
            mutator: new TranslocationMutator());
        #endregion move-mutator

        var final = (genetic with { PopulationSize = 10, MaximumGenerations = 5 })
            .RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
        final.Population.EvaluatedCandidates.Count.ShouldBe(10);
    }

    [Fact]
    public void AHillClimberImprovesTheChildrenOfAGeneticAlgorithm()
    {
        var problem = Problem;

        #region local-search-refiner
        var climber = HillClimber.For(problem, new InversionNeighborhood());

        var genetic = GeneticAlgorithm.For(problem) with
        {
            Refiner = climber.AsLocalSearch()
        };
        #endregion local-search-refiner

        var final = (genetic with { PopulationSize = 5, MaximumGenerations = 2 })
            .RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
        final.Population.EvaluatedCandidates.All(IsLocalOptimum).ShouldBeTrue();

        bool IsLocalOptimum(EvaluatedCandidate<Permutation> tour)
        {
            var start = SingleSolutionState.From(tour);
            return !climber.RunStreaming(problem, RandomNumberGenerator.Create(1), start, TestContext.Current.CancellationToken)
                .Any();
        }
    }

    private static TravelingSalesmanProblem CreateProblem()
    {
        var random = RandomNumberGenerator.Create(7);
        return new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData([
            .. Enumerable.Range(0, 30).Select(_ => (random.NextDouble(), random.NextDouble()))
        ]));
    }
}
