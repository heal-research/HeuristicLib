using System.Collections.Concurrent;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.LocalSearch;

public class HillClimberMoveTests
{
    // Integer distances make the move scores and the full evaluations equal, not only close.
    private static readonly TravelingSalesmanProblem Tour = CreateTourProblem(cities: 12);

    [Theory]
    [InlineData(LocalSearchDirection.FirstImprovement)]
    [InlineData(LocalSearchDirection.BestImprovement)]
    public void AListOfEveryMove_EndsAtALocalOptimum(LocalSearchDirection direction)
    {
        var states = Climb(HillClimber.For(Tour, new InversionNeighborhood(), direction: direction, batchSize: 7), Tour);

        states.Count.ShouldBeGreaterThan(2, "The start should not be a local optimum already.");
        states.Zip(states.Skip(1)).ShouldAllBe(step => Score(step.Second) < Score(step.First));
        states.Select(Score).ShouldBe(states.Select(static state => FullScore(state.EvaluatedCandidate.Candidate)));
        var last = states[^1];
        new InversionNeighborhood().ListMoves(last.EvaluatedCandidate.Candidate)
            .ShouldAllBe(move => FullScore(move.Apply(last.EvaluatedCandidate.Candidate)) >= Score(last));
    }

    [Theory]
    [InlineData(LocalSearchDirection.FirstImprovement)]
    [InlineData(LocalSearchDirection.BestImprovement)]
    public void WithAndWithoutScores_TheSearchTakesTheSameSteps(LocalSearchDirection direction)
    {
        var scored = HillClimber.For(Tour, new InversionNeighborhood(), direction: direction, batchSize: 7);

        var expected = Climb(scored with { Evaluator = WithoutScores(scored.Evaluator) }, Tour)
            .Select(state => state.EvaluatedCandidate)
            .ToArray();

        Climb(scored, Tour).Select(state => state.EvaluatedCandidate).ShouldBe(expected);
    }

    // The start 0 has the moves -1 to -8 in batches of two. First improvement takes the best move of the first batch, best
    // improvement the best move of all batches.
    [Theory]
    [InlineData(LocalSearchDirection.FirstImprovement, -2, 2)]
    [InlineData(LocalSearchDirection.BestImprovement, -8, 8)]
    public void Direction_DecidesHowManyMovesAStepScores(LocalSearchDirection direction, int expected, int expectedScores)
    {
        var problem = StepProblem(static candidate => candidate);
        var algorithm = HillClimber.Create(
            new ConstantCreator(0), new StepNeighborhood([-1, -2, -3, -4, -5, -6, -7, -8]), direction: direction, batchSize: 2);
        var counting = algorithm.Counting(algorithm.Neighborhood, out var scores, OperatorCountMetric.Candidates);

        var run = counting.TerminatedAfterIterations(2)
            .CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var final = run.Complete();

        final.EvaluatedCandidate.Candidate.ShouldBe(expected);
        run.Result(scores).CurrentCount.ShouldBe(expectedScores);
    }

    [Fact]
    public void AScoredNeighborhood_LeavesOneFullEvaluationPerStep()
    {
        var evaluated = new ConcurrentQueue<int>();
        var problem = ScoredProblem(candidate =>
        {
            evaluated.Enqueue(candidate);
            return Math.Abs(candidate);
        }, static candidate => Math.Abs(candidate));

        // From 3 the search steps to 2, 1 and 0, where every move is worse. That step checks the first of the two best.
        var algorithm = HillClimber.Create(new ConstantCreator(3), new StepNeighborhood([1, -1]));

        Climb(algorithm, problem).Select(state => state.EvaluatedCandidate.Candidate).ShouldBe([3, 2, 1, 0]);
        evaluated.ShouldBe([3, 2, 1, 0, 1]);
    }

    [Theory]
    [InlineData(LocalSearchDirection.FirstImprovement)]
    [InlineData(LocalSearchDirection.BestImprovement)]
    public void AScoreTheFullEvaluationContradicts_EndsTheRun(LocalSearchDirection direction)
    {
        var problem = ScoredProblem(static candidate => candidate == 3 ? -1 : 0, static _ => -10);
        var algorithm = HillClimber.Create(new ConstantCreator(0), new StepNeighborhood([1, 2, 3]), direction: direction, batchSize: 1);

        Should.Throw<InvalidOperationException>(() => Climb(algorithm, problem)).Message
            .ShouldBe(
                "StepMove { Step = 1 } has the score [-10] for ScoringProblem, but the full evaluation of the neighbor gives [0]. " +
                "Possible causes: IScoresMoves is wrong for this kind of move or for one the search accepted before, " +
                "in the problem or in scores added to the evaluator; the objective draws random numbers; " +
                "the data changed between score and evaluation; an evaluator changes qualities but not scores, " +
                "or hides a limit because it does not pass on EvaluateWithinLimit; " +
                "the problem passes on the scores of a problem with another objective; " +
                "the quality is a small rest of much larger amounts, so that rounding decides; " +
                "or the start was evaluated by another evaluator than the one of the search, as can happen in nested algorithms.");
        Climb(algorithm with { Evaluator = WithoutScores(algorithm.Evaluator) }, problem)
            .Select(state => state.EvaluatedCandidate.Candidate)
            .ShouldBe([0, 3]);
    }

    // Every score says 5, which hides that the neighbor is better than the start.
    [Theory]
    [InlineData(LocalSearchDirection.FirstImprovement)]
    [InlineData(LocalSearchDirection.BestImprovement)]
    public void AScoreThatHidesAnImprovement_EndsTheRunAtTheLastStep(LocalSearchDirection direction)
    {
        var problem = ScoredProblem(static candidate => -candidate, static _ => 5);

        Should.Throw<InvalidOperationException>(() => Climb(
            HillClimber.Create(new ConstantCreator(0), new StepNeighborhood([1, 2, 3]), direction: direction, batchSize: 1), problem))
            .Message.ShouldStartWith("StepMove { Step = 1 } has the score [5] for ScoringProblem");
    }

    // The last batch holds the better of the neighbors, and that is the one the step checks.
    [Fact]
    public void AStepWithoutAnImprovement_ChecksTheBestNeighborOfAllBatches()
    {
        var evaluated = new ConcurrentQueue<int>();
        var problem = ScoredProblem(candidate =>
        {
            evaluated.Enqueue(candidate);
            return candidate;
        }, static candidate => candidate);

        Climb(HillClimber.Create(new ConstantCreator(0), new StepNeighborhood([3, 2, 1]), batchSize: 1), problem).ShouldHaveSingleItem();

        evaluated.ShouldBe([0, 1]);
    }

    // A difference that rounding explains is no contradiction, but the neighbor is not better either.
    [Fact]
    public void ANeighborThatIsBetterOnlyByRounding_IsSkipped()
    {
        var problem = ScoredProblem(static _ => 1, static _ => 1 - 1e-12);

        Climb(HillClimber.Create(new ConstantCreator(0), new StepNeighborhood([1])), problem).ShouldHaveSingleItem();
    }

    [Fact]
    public void ACandidateWithoutMoves_EndsTheSearch()
    {
        var problem = CreateTourProblem(cities: 1);

        Climb(HillClimber.For(problem, new InversionNeighborhood()), problem).ShouldHaveSingleItem();
    }

    // The start was scored 10, but its score is 0 now, and no move is better than that.
    [Fact]
    public void WithoutAnImprovement_TheReevaluatedIncumbentIsPublishedOnce()
    {
        var problem = StepProblem(static candidate => candidate);
        var algorithm = HillClimber.Create(new ConstantCreator(0), new StepNeighborhood([1]), reevaluation: Trigger.EveryIteration());

        var start = SingleSolutionState.From(0, new ObjectiveVector(10));
        var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), start, TestContext.Current.CancellationToken)
            .ToList();

        states.ShouldHaveSingleItem().EvaluatedCandidate.ShouldBe(0.ToEvaluated(0.0));
    }

    // The limit has nothing left for the reevaluation, and its fallback is no quality of the start.
    [Fact]
    public void AUsedUpLimit_LeavesTheIncumbentAsItIs()
    {
        var algorithm = HillClimber.Create(
            new ConstantCreator(3), new StepNeighborhood([-1]), evaluator: new ProblemEvaluator<int>().LimitEvaluations(1),
            reevaluation: Trigger.EveryIteration());

        Climb(algorithm, StepProblem(static candidate => candidate)).ShouldHaveSingleItem().EvaluatedCandidate.ShouldBe(3.ToEvaluated(3.0));
    }

    // The start, one score and its comparison use up the limit, so the better neighbor cannot be evaluated again.
    [Fact]
    public void ABetterNeighborWithoutAnEvaluationLeft_IsNotPublished()
    {
        var algorithm = HillClimber.Create(
            new ConstantCreator(3), new StepNeighborhood([-1]),
            evaluator: new ProblemEvaluator<int>().LimitEvaluations(3).VerifyingScores());

        Climb(algorithm, StepProblem(static candidate => candidate)).ShouldHaveSingleItem();
    }

    // The start and two scores leave one evaluation, and the neighbor without a score takes it. The best score then cannot be
    // confirmed, so the climber moves to the neighbor that was evaluated.
    [Fact]
    public void WhenNoEvaluationIsLeftForTheBestScore_TheBestEvaluatedNeighborIsTaken()
    {
        var neighborhood = new StepNeighborhood([-3, -2]).UnionWith(new DecrementMutator().Sampled(1));
        var algorithm = HillClimber.Create(
            new ConstantCreator(3), neighborhood, evaluator: new ProblemEvaluator<int>().LimitEvaluations(4),
            direction: LocalSearchDirection.BestImprovement, batchSize: 2);

        Climb(algorithm, StepProblem(static candidate => candidate))
            .Select(state => state.EvaluatedCandidate)
            .ShouldBe([3.ToEvaluated(3.0), 2.ToEvaluated(2.0)]);
    }

    // Without a total order the climber moves only to a neighbor that dominates. 1 trades one objective for the other, and
    // 2 dominates the start.
    [Fact]
    public void WithoutATotalOrder_OnlyADominatingNeighborIsTaken()
    {
        var problem = new ScoringProblem(Score, Score, MultiObjective.Minimize(2));
        var algorithm = HillClimber.Create(new ConstantCreator(0), new StepNeighborhood([1, 2]));

        Climb(algorithm, problem).Select(state => state.EvaluatedCandidate.Candidate).ShouldBe([0, 2]);

        static ObjectiveVector Score(int candidate)
        {
            return candidate switch
            {
                0 => [3.0, 3.0],
                1 => [1.0, 4.0],
                2 => [2.0, 3.0],
                _ => [0.0, 5.0]
            };
        }
    }

    // batchSize: acts as one for size <= 0, the nearest intended size.
    [Theory]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public void ABatchSizeBelowOne_ClimbsLikeOne(int batchSize)
    {
        var climber = HillClimber.For(Tour, new InversionNeighborhood());

        Climb(climber with { BatchSize = batchSize }, Tour).Select(state => state.EvaluatedCandidate)
            .ShouldBe(Climb(climber with { BatchSize = 1 }, Tour).Select(state => state.EvaluatedCandidate));
    }

    // Neither the endless list of moves nor the scores look at the token.
    [Fact]
    public void Cancellation_StopsAStepBetweenBatches()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var scored = 0;
        var problem = ScoredProblem(static _ => 0, _ =>
        {
            if (++scored == 5)
                cancellation.Cancel();
            return 1;
        });
        var algorithm = HillClimber.Create(new ConstantCreator(0), new EndlessNeighborhood(), batchSize: 2);

        Should.Throw<OperationCanceledException>(() => algorithm
            .RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token)
            .ToList());

        scored.ShouldBe(6, "The batch that was running is finished.");
    }

    // The fallback of -100 would rank best, but nobody evaluated the start.
    [Fact]
    public void AUsedUpLimit_LeavesNoStart()
    {
        var evaluator = new ProblemEvaluator<int>().LimitEvaluations(0, fallbackObjectiveVector: -100);

        Climb(
            HillClimber.Create(new ConstantCreator(0), new StepNeighborhood([1]), evaluator: evaluator),
            StepProblem(static candidate => -candidate))
            .ShouldBeEmpty();
    }

    // The scores of 1 promise the most, but only by rounding: its full evaluation is not better. The 2 is better in both.
    [Theory]
    [InlineData(LocalSearchDirection.FirstImprovement, false)]
    [InlineData(LocalSearchDirection.BestImprovement, true)]
    public void AnImprovementOnlyByRounding_HidesNoRealOne(LocalSearchDirection direction, bool isEvaluated)
    {
        const double start = 1e12;
        var problem = ScoredProblem(
            static candidate => candidate == 2 ? start - 200 : start, static candidate => candidate == 1 ? start - 500 : start - 200);
        var evaluator = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<int, DummySearchSpace<int>, ScoringProblem>(problem)
            .Resolve(new ProblemEvaluator<int>());
        Neighbors<int>[] batches = [
            Neighbors.FromMoves<int, StepMove>(0, [new(1)]),
            isEvaluated ? Neighbors.FromBuilt(0, [2]) : Neighbors.FromMoves<int, StepMove>(0, [new(2)])
        ];

        evaluator.FindImprovement(batches, 0.ToEvaluated(start), direction, RandomNumberGenerator.Create(42), problem)
            .ShouldBe(2.ToEvaluated(start - 200));
    }

    // The 1 has the better score, but the 2 is better by its full evaluation, and both improve on the start.
    [Fact]
    public void AFullEvaluationBetterThanTheConfirmedScore_Wins()
    {
        const double start = 1e12;
        var problem = ScoredProblem(static candidate => candidate == 2 ? start - 300 : start - 100, static _ => start - 500);
        var evaluator = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<int, DummySearchSpace<int>, ScoringProblem>(problem)
            .Resolve(new ProblemEvaluator<int>());
        Neighbors<int>[] batches = [Neighbors.FromBuilt(0, [2]), Neighbors.FromMoves<int, StepMove>(0, [new(1)])];

        evaluator.FindImprovement(
            batches, 0.ToEvaluated(start), LocalSearchDirection.BestImprovement, RandomNumberGenerator.Create(42), problem)
            .ShouldBe(2.ToEvaluated(start - 300));
    }

    private static List<SingleSolutionState<TCandidate>> Climb<TCandidate, TSearchSpace, TProblem>(
        HillClimber<TCandidate> algorithm, Problem<TProblem, TCandidate, TSearchSpace> problem)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .ToList();
    }

    // An evaluator that repeats its child does not pass scores on, so every neighbor is built and evaluated.
    private static RepeatingEvaluator<TCandidate> WithoutScores<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        return RepeatingEvaluator.Create(evaluator, repetitions: 1);
    }

    private static double Score(SingleSolutionState<Permutation> state) => state.EvaluatedCandidate.ObjectiveVector[0];

    private static double FullScore(Permutation tour) => Tour.Evaluate(tour, RandomNumberGenerator.NoRandom)[0];

    private static TravelingSalesmanProblem CreateTourProblem(int cities)
    {
        var random = RandomNumberGenerator.Create(7);
        var coordinates = Enumerable.Range(0, cities).Select(_ => ((double)random.NextInt(1000), (double)random.NextInt(1000))).ToArray();
        return new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData(coordinates, DistanceMeasure.Manhattan));
    }

    private static ScoringProblem StepProblem(Func<int, ObjectiveVector> score) => ScoredProblem(score, score);

    private static ScoringProblem ScoredProblem(Func<int, ObjectiveVector> evaluate, Func<int, ObjectiveVector> score)
    {
        return new(evaluate, score, SingleObjective.Minimize);
    }

    // Scores a neighbor with another function than it evaluates it with, so a test can tell them apart.
    private sealed class ScoringProblem(
        Func<int, ObjectiveVector> evaluate, Func<int, ObjectiveVector> score, ObjectiveDirections objective)
        : SingleSolutionProblem<ScoringProblem, int, DummySearchSpace<int>>(objective, DummySearchSpace<int>.Instance),
          IScoresMoves<int, StepMove>
    {
        public override ObjectiveVector Evaluate(
            int candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return evaluate(candidate);
        }

        public IReadOnlyList<ObjectiveVector> ScoreMoves(int current, ObjectiveVector quality, IReadOnlyList<StepMove> moves)
        {
            return moves.Select(move => score(move.Apply(current))).ToArray();
        }
    }

    private readonly record struct StepMove(int Step) : IMove<int>
    {
        public int Apply(int candidate) => candidate + Step;
    }

    private sealed record ConstantCreator(int Value) : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => Enumerable.Repeat(Value, count).ToArray();
    }

    private sealed record DecrementMutator : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
        {
            return [.. parents.Select(static parent => parent - 1)];
        }
    }

    private sealed record StepNeighborhood(ValueArray<int> Steps) : MoveNeighborhood<int, StepMove>
    {
        public override IEnumerable<StepMove> ListMoves(int current) => Steps.Select(static step => new StepMove(step));
    }

    private sealed record EndlessNeighborhood : MoveNeighborhood<int, StepMove>
    {
        public override IEnumerable<StepMove> ListMoves(int current)
        {
            return Enumerable.InfiniteSequence(1, 1).Select(static step => new StepMove(step));
        }
    }
}
