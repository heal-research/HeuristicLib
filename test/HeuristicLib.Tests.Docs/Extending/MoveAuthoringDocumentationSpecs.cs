#region move-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
#endregion move-imports
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

public sealed class MoveAuthoringDocumentationSpecs
{
    private static readonly TwoMachineProblem Problem = new([7, 3, 9, 4, 6, 8, 2, 5]);

    [Fact]
    public void AMoveIsListedSampledAndScored()
    {
        var problem = Problem;

        #region move-usage
        var climber = HillClimber.For(problem, new ExchangeNeighborhood(), creator: new RandomBoolVectorCreator());
        #endregion move-usage

        var states = climber
            .RunStreaming(problem, RandomNumberGenerator.Create(3), cancellationToken: TestContext.Current.CancellationToken)
            .ToArray();
        states[^1].EvaluatedCandidate.ObjectiveVector[0].ShouldBeLessThan(states[0].EvaluatedCandidate.ObjectiveVector[0]);
        var parent = new BoolVector(true, false, false, true, false, false, false, false);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, TwoMachineProblem>(problem);
        var neighbors = scope.Resolve(climber.Neighborhood)
            .Explore(parent, batchSize: 100, RandomNumberGenerator.Create(1))
            .ShouldHaveSingleItem();
        neighbors.Count.ShouldBe(12);
        neighbors.ScoreWith(problem, problem.Evaluate(parent, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken))
            .ShouldNotBeNull();
        var mutant = scope.Resolve(new ExchangeMutator()).Mutate([parent], RandomNumberGenerator.Create(1)).ShouldHaveSingleItem();
        mutant.ShouldNotBe(parent);
        mutant.Count(static second => second).ShouldBe(2);
        new ExchangeMutator().TryDrawMove(new BoolVector(true, true), RandomNumberGenerator.Create(1), out _).ShouldBeFalse();
    }

    [Fact]
    public void ScoresAreAddedToTheEvaluator()
    {
        var problem = Problem;

        #region separate-scores-usage
        var evaluator = new ProblemEvaluator<BoolVector>()
            .WithMoveScores(new ReassignmentScores(problem.Hours));

        var climber = HillClimber.For(
            problem,
            new BitFlipNeighborhood(),
            creator: new RandomBoolVectorCreator(),
            evaluator: evaluator);
        #endregion separate-scores-usage

        var verified = climber with { Evaluator = evaluator.VerifyingScores() };
        Climb(verified).ShouldBe(Climb(climber));
        Climb(climber).ShouldNotBeEmpty();

        SingleSolutionState<BoolVector>[] Climb(HillClimber<BoolVector> search)
        {
            return search.RunStreaming(problem, RandomNumberGenerator.Create(3), cancellationToken: TestContext.Current.CancellationToken)
                .ToArray();
        }
    }

    [Fact]
    public void ANeighborhoodReadsTheProblem()
    {
        // The first machine has the jobs of 3 and 6 hours. Five jobs of the second one are longer than 3 and three longer than 6.
        var current = new BoolVector(true, false, true, true, false, true, true, true);
        var moves = new RelievingNeighborhood().ListMoves(current, Problem.SearchSpace, Problem).ToArray();

        Problem.Difference(current).ShouldBe(26);
        moves.Length.ShouldBe(8);
        moves.ShouldAllBe(move => Problem.Difference(move.Apply(current)) < 26);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, TwoMachineProblem>(Problem)
            .Resolve(new RelievingNeighborhood());
        executor.Explore(current, batchSize: 100, RandomNumberGenerator.NoRandom).ShouldHaveSingleItem().Count.ShouldBe(8);
    }

    [Fact]
    public void DerivedNeighborsGiveTheSameScores()
    {
        var current = new BoolVector(true, false, false, true, false, false, false, false);
        var quality = Problem.Evaluate(current, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken);
        var neighbors = Neighbors.FromMoves(current, new ExchangeNeighborhood().ListMoves(current).ToArray());
        var halved = new HalvedNeighbors<BoolVector>(neighbors);

        halved.ScoreWith(Problem, quality).ShouldBe(neighbors.ScoreWith(Problem, quality));
        halved.Select([7, 2, 9]).ScoreWith(Problem, quality).ShouldBe(neighbors.Select([7, 2, 9]).ScoreWith(Problem, quality));
        halved.BuildAll().ShouldBe(neighbors.BuildAll());
        halved.GetMove(3).ShouldBe(neighbors.GetMove(3));
    }

    #region move-score-test
    [Fact]
    public void AScore_EqualsTheFullEvaluationOfTheNeighbor()
    {
        var problem = new TwoMachineProblem([7, 3, 9, 4]);
        var candidate = new BoolVector(true, false, false, true);
        var quality = problem.Evaluate(candidate, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken);

        var moves = new ExchangeNeighborhood().ListMoves(candidate).ToArray();
        var scores = problem.ScoreMoves(candidate, quality, moves);

        var expected = moves.Select(move => problem.Evaluate(
            move.Apply(candidate), RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken));
        scores.ShouldBe(expected);
    }
    #endregion move-score-test
}

#region move-type
// Exchanges a job of the first machine with one of the second.
public readonly record struct ExchangeMove(int First, int Second) : IMove<BoolVector>
{
    public BoolVector Apply(BoolVector candidate)
    {
        var assignment = candidate.ToArray();
        (assignment[First], assignment[Second]) = (assignment[Second], assignment[First]);
        return new BoolVector(assignment);
    }
}
#endregion move-type

#region move-mutator
public sealed record ExchangeMutator : MoveMutator<BoolVector, ExchangeMove>
{
    public override bool TryDrawMove(BoolVector current, IRandomNumberGenerator random, out ExchangeMove move)
    {
        var jobs = Enumerable.Range(0, current.Count).ToLookup(job => current[job]);
        var (first, second) = (jobs[false].ToArray(), jobs[true].ToArray());
        if (first.Length == 0 || second.Length == 0)
        {
            move = default;
            return false;
        }

        move = new ExchangeMove(first[random.NextInt(first.Length)], second[random.NextInt(second.Length)]);
        return true;
    }
}
#endregion move-mutator

#region move-neighborhood
public sealed record ExchangeNeighborhood : MoveNeighborhood<BoolVector, ExchangeMove>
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
#endregion move-neighborhood

#region problem-neighborhood
// Lists only the exchanges that shorten the machine that works longer.
public sealed record RelievingNeighborhood
    : MoveNeighborhood<BoolVector, BoolVectorSearchSpace, TwoMachineProblem, ExchangeMove>
{
    public override IEnumerable<ExchangeMove> ListMoves(
        BoolVector current,
        BoolVectorSearchSpace searchSpace,
        TwoMachineProblem problem)
    {
        var difference = problem.Difference(current);
        return new ExchangeNeighborhood()
            .ListMoves(current)
            .Where(move => difference * (problem.Hours[move.Second] - problem.Hours[move.First]) > 0);
    }
}
#endregion problem-neighborhood

#region derived-neighbors
// Scores the two halves of a batch at the same time.
internal sealed class HalvedNeighbors<TCandidate>(Neighbors<TCandidate> inner)
    : Neighbors<TCandidate>(inner.Current)
{
    public override int Count => inner.Count;

    public override TCandidate Build(int index) => inner.Build(index);

    public override IMove<TCandidate> GetMove(int index) => inner.GetMove(index);

    public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
    {
        return new HalvedNeighbors<TCandidate>(inner.Select(indices));
    }

    public override IReadOnlyList<ObjectiveVector>? ScoreWith(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality)
    {
        var half = Count / 2;
        IReadOnlyList<ObjectiveVector>? first = null;
        IReadOnlyList<ObjectiveVector>? second = null;
        Parallel.Invoke(
            () => first = inner.Take(half).ScoreWith(provider, quality),
            () => second = inner.Select([.. Enumerable.Range(half, Count - half)]).ScoreWith(provider, quality));
        return first is null || second is null ? null : [.. first, .. second];
    }
}
#endregion derived-neighbors

#region move-problem
// Assigns each job to one of two machines so that both finish at nearly the same time.
public sealed class TwoMachineProblem(ValueArray<int> hours)
    : SingleSolutionProblem<TwoMachineProblem, BoolVector, BoolVectorSearchSpace>(
        SingleObjective.Minimize, new BoolVectorSearchSpace(hours.Count)),
      IScoresMoves<BoolVector, ExchangeMove>
{
    public ValueArray<int> Hours => hours;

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

    public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<ExchangeMove> moves)
    {
        var difference = Difference(current);
        return moves
            .Select(move => new ObjectiveVector(Math.Abs(difference + 2 * (hours[move.First] - hours[move.Second]))))
            .ToArray();
    }
}
#endregion move-problem

#region separate-scores
// Scores handing one job to the other machine, for a problem that does not know this move.
public sealed class ReassignmentScores(ValueArray<int> hours) : IScoresMoves<BoolVector, BitFlipMove>
{
    public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<BitFlipMove> moves)
    {
        var difference = hours.Zip(current, static (duration, second) => second ? duration : -duration).Sum();
        return moves
            .Select(move => new ObjectiveVector(Math.Abs(difference
                + 2 * (current[move.Position] ? -hours[move.Position] : hours[move.Position]))))
            .ToArray();
    }
}
#endregion separate-scores
