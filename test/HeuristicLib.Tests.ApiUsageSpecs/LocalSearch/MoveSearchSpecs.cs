using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.LocalSearch;

public class MoveSearchSpecs
{
    // The user names the neighborhood. The problem knows how to score its moves quickly, and the search ends when none of them
    // improves the tour.
    [Fact]
    public void ATourIsImproved_UntilNoSegmentReversalShortensIt()
    {
        var problem = CreateTourProblem(cities: 40);
        var climber = HillClimber.For(problem, new InversionNeighborhood());

        var run = climber
            .Counting(climber.Evaluator, out var evaluations, OperatorCountMetric.Candidates)
            .Counting(climber.Evaluator, out var scored, OperatorCountMetric.ScoredNeighbors)
            .Counting(climber.Neighborhood, out var examined, OperatorCountMetric.Candidates)
            .CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var final = run.Complete().EvaluatedCandidate;

        var neighbors = new InversionNeighborhood().ListMoves(final.Candidate).Select(move => move.Apply(final.Candidate));
        neighbors.Min(neighbor => problem.Evaluate(neighbor, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken)[0])
            .ShouldBeGreaterThan(final.ObjectiveVector[0] - 1e-9);
        run.Result(scored).CurrentCount.ShouldBe(run.Result(examined).CurrentCount);
        run.Result(evaluations).CurrentCount
            .ShouldBeInRange(
                run.Result(scored).CurrentCount, run.Result(scored).CurrentCount * 21 / 20,
                "A scored neighbor counts as an evaluation, and few neighbors need a full one.");
    }

    // Listing every reversal of a long tour takes a while, so each step looks at a random sample instead.
    [Fact]
    public void ALargeNeighborhood_IsSampled()
    {
        var problem = CreateTourProblem(cities: 200);
        var climber = HillClimber.For(
            problem, mutator: new InversionMutator(), maxNeighbors: 500, direction: LocalSearchDirection.BestImprovement);

        var states = climber.TerminatedAfterIterations(50)
            .RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToArray();

        states[^1].EvaluatedCandidate.ObjectiveVector[0].ShouldBeLessThan(0.7 * states[0].EvaluatedCandidate.ObjectiveVector[0]);
    }

    // When one neighborhood is exhausted, the next kind of move can still improve the tour.
    [Fact]
    public void ClimbersOverDifferentMoves_FollowEachOther()
    {
        var problem = CreateTourProblem(cities: 40);
        var reversals = HillClimber.For(problem, new InversionNeighborhood());
        var insertions = HillClimber.For(problem, new InsertionNeighborhood());

        var reversed = reversals.RunToCompletion(
            problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var final = reversals.Then(insertions)
            .RunToCompletion(problem, RandomNumberGenerator.Create(42), reversed, cancellationToken: TestContext.Current.CancellationToken);

        final.EvaluatedCandidate.ObjectiveVector[0].ShouldBeLessThan(reversed.EvaluatedCandidate.ObjectiveVector[0]);
    }

    // One mutator changes the individuals of a genetic algorithm and is the neighborhood of a hill climber.
    [Fact]
    public void TheSameMutator_MutatesInAGeneticAlgorithmAndLeadsAHillClimber()
    {
        var problem = CreateTourProblem(cities: 40);
        var mutator = new TranslocationMutator();
        var genetic = GeneticAlgorithm.For(problem, mutator: mutator, populationSize: 20, maximumGenerations: 20);
        var climber = HillClimber.For(problem, mutator: mutator, maxNeighbors: 200);

        var evolved = genetic.RunToCompletion(
            problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var best = evolved.Population.EvaluatedCandidates.MinBy(static candidate => candidate.ObjectiveVector[0]).ShouldNotBeNull();
        var climbed = climber.RunToCompletion(
            problem, RandomNumberGenerator.Create(42), SingleSolutionState.From(best),
            cancellationToken: TestContext.Current.CancellationToken);

        climbed.EvaluatedCandidate.ObjectiveVector[0].ShouldBeLessThan(best.ObjectiveVector[0]);
    }

    // A problem outside the library scores a move of the library. It knows nothing of the exchanges, so they are evaluated in full.
    [Fact]
    public void AUsersProblem_ScoresAMoveOfTheLibrary()
    {
        var problem = new TwoMachineProblem([7, 3, 9, 4, 6, 8, 2, 5]);

        var flips = HillClimber.For(problem, new BitFlipNeighborhood());
        var exchanges = HillClimber.For(problem, new ExchangeNeighborhood());
        var final = flips.Then(exchanges)
            .RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .EvaluatedCandidate;

        final.ObjectiveVector.ShouldBe(problem.Evaluate(
            final.Candidate, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken));
        final.ObjectiveVector[0].ShouldBe(0, "The jobs take 44 hours, and an even split exists.");
    }

    // The library's problem scores no Or-opt moves. The user has a neighborhood for them and adds its scores.
    [Fact]
    public void AnAddedNeighborhood_BringsItsScores()
    {
        var problem = CreateTourProblem(cities: 40);
        var evaluator = new ProblemEvaluator<Permutation>().WithMoveScores(new OrOptScores(problem.ProblemData));
        var neighborhood = new InversionNeighborhood().UnionWith(new OrOptNeighborhood());
        var climber = HillClimber.For(problem, neighborhood, evaluator: evaluator);

        var run = climber
            .Counting(climber.Neighborhood, out var examined, OperatorCountMetric.Candidates)
            .Counting(climber.Evaluator, out var scored, OperatorCountMetric.ScoredNeighbors)
            .CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var final = run.Complete().EvaluatedCandidate;

        run.Result(scored).CurrentCount.ShouldBe(run.Result(examined).CurrentCount);
        var verified = climber with { Evaluator = evaluator.VerifyingScores() };
        verified.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .EvaluatedCandidate.ShouldBe(final, "Every score agrees with a full evaluation.");
    }

    // Whoever adds scores wants a fast search, so a move without scores is a mistake.
    [Fact]
    public void AMoveWithoutScores_StopsTheRunOnceScoresAreAdded()
    {
        var problem = CreateTourProblem(cities: 40);
        var climber = HillClimber.For(problem, mutator: new Swap3Mutator());
        var strict = climber with { Evaluator = climber.Evaluator.WithMoveScores(new OrOptScores(problem.ProblemData)) };

        Should.NotThrow(() => climber.RunToCompletion(
            problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken));
        Should.Throw<InvalidOperationException>(() => strict
            .CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .Complete())
            .Message.ShouldContain(nameof(Swap3Move));
    }

    // A short climb improves every tour of a genetic algorithm. All of them share the evaluator, so its counter sees them.
    [Fact]
    public void AHillClimber_ImprovesTheToursOfAGeneticAlgorithm()
    {
        var problem = CreateTourProblem(cities: 40);
        var evaluator = new ProblemEvaluator<Permutation>();
        var climber = HillClimber.For(problem, mutator: new InversionMutator(), evaluator: evaluator).TerminatedAfterIterations(10);

        var memetic = GeneticAlgorithm.For(
            problem, evaluator: evaluator, refiner: climber.AsLocalSearch(evaluator), populationSize: 10, maximumGenerations: 10);

        BestLength(memetic).ShouldBeLessThan(0.8 * BestLength(memetic with { Refiner = null }));

        double BestLength(GeneticAlgorithm<Permutation> algorithm)
        {
            return algorithm
                .RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
                .Population.EvaluatedCandidates.Min(static member => member.ObjectiveVector[0]);
        }
    }

    // Moves up to three neighboring cities to another place of the tour.
    private readonly record struct OrOptMove(int Start, int Length, int Destination) : IMove<Permutation>
    {
        public Permutation Apply(Permutation candidate) => new TranslocationMove(Start, Start + Length - 1, Destination).Apply(candidate);
    }

    private sealed record OrOptNeighborhood : MoveNeighborhood<Permutation, OrOptMove>
    {
        public override IEnumerable<OrOptMove> ListMoves(Permutation current)
        {
            for (var length = 1; length <= 3; length++)
            {
                for (var start = 0; start <= current.Count - length; start++)
                {
                    for (var destination = 0; destination <= current.Count - length; destination++)
                    {
                        if (destination != start)
                            yield return new OrOptMove(start, length, destination);
                    }
                }
            }
        }
    }

    private sealed record OrOptScores(ITravelingSalesmanProblemData Data) : IScoresMoves<Permutation, OrOptMove>
    {
        public IReadOnlyList<ObjectiveVector> ScoreMoves(Permutation current, ObjectiveVector quality, IReadOnlyList<OrOptMove> moves)
        {
            return [.. moves.Select(move => new ObjectiveVector(quality[0] + Change(current, move)))];
        }

        // The segment leaves a gap that is closed, and it opens another one.
        private double Change(Permutation tour, OrOptMove move)
        {
            var (count, end) = (tour.Count, move.Start + move.Length - 1);
            int City(int position) => tour[(position + count) % count];
            int Remaining(int position)
            {
                return (position + count - move.Length) % (count - move.Length) is var rest && rest < move.Start
                    ? tour[rest]
                    : tour[rest + move.Length];
            }

            var (first, last) = (tour[move.Start], tour[end]);
            var (before, after) = (Remaining(move.Destination - 1), Remaining(move.Destination));
            return Data.GetDistance(City(move.Start - 1), City(end + 1))
                - Data.GetDistance(City(move.Start - 1), first) - Data.GetDistance(last, City(end + 1))
                + Data.GetDistance(before, first) + Data.GetDistance(last, after) - Data.GetDistance(before, after);
        }
    }

    private static TravelingSalesmanProblem CreateTourProblem(int cities)
    {
        var random = RandomNumberGenerator.Create(7);
        return new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData([
            .. Enumerable.Range(0, cities).Select(_ => (random.NextDouble(), random.NextDouble()))
        ]));
    }

    // Assigns each job to one of two machines so that both finish at nearly the same time.
    private sealed class TwoMachineProblem(ValueArray<int> hours)
        : SingleSolutionProblem<TwoMachineProblem, BoolVector, BoolVectorSearchSpace>(
            SingleObjective.Minimize, new BoolVectorSearchSpace(hours.Count)),
          IRecommends<IOperator<Creation, BoolVector>>,
          IScoresMoves<BoolVector, BitFlipMove>
    {
        // Positive when the second machine works longer.
        public int Difference(BoolVector assignment)
        {
            return hours.Zip(assignment, static (duration, second) => second ? duration : -duration).Sum();
        }

        public override ObjectiveVector Evaluate(
            BoolVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return Math.Abs(Difference(candidate));
        }

        public bool TryCreateRecommendedOperator([NotNullWhen(true)] out IOperator<Creation, BoolVector>? recommendation)
        {
            recommendation = new RandomBoolVectorCreator();
            return true;
        }

        // The difference is computed once per batch, and each flip then changes it by twice the job's hours.
        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<BitFlipMove> moves)
        {
            var difference = Difference(current);
            return moves
                .Select(move => difference + (current[move.Position] ? -2 : 2) * hours[move.Position])
                .Select(static changed => new ObjectiveVector(Math.Abs(changed)))
                .ToArray();
        }
    }

    // Swaps a job of the first machine with one of the second.
    private readonly record struct ExchangeMove(int First, int Second) : IMove<BoolVector>
    {
        public BoolVector Apply(BoolVector candidate)
        {
            var assignment = candidate.ToArray();
            (assignment[First], assignment[Second]) = (assignment[Second], assignment[First]);
            return new BoolVector(assignment);
        }
    }

    private sealed record ExchangeNeighborhood : MoveNeighborhood<BoolVector, ExchangeMove>
    {
        public override IEnumerable<ExchangeMove> ListMoves(BoolVector current)
        {
            return Enumerable.Range(0, current.Count)
                .Where(first => !current[first])
                .SelectMany(first => Enumerable.Range(0, current.Count)
                    .Where(second => current[second])
                    .Select(second => new ExchangeMove(first, second)));
        }
    }
}
