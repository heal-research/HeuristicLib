using HEAL.HeuristicLib.Interop.RoarNet;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experimental.Interop.RoarNet.HLib2RoarNet;

public sealed class RoarNetNeighborhoodTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RandomMove_OfASolutionWithoutMoves_ReturnsNull(bool withMutator)
    {
        var problem = CreateProblem(moveCount: 0, withMutator);

        problem.LocalNeighbourhood().RandomMove(problem.EmptySolution()).ShouldBeNull();
    }

    // The solution is 5, and the moves add 1 to 4. Every request draws again.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RandomMove_DrawsAMoveForEveryRequest(bool withMutator)
    {
        var problem = CreateProblem(moveCount: 4, withMutator);
        var solution = problem.EmptySolution();
        var neighborhood = problem.LocalNeighbourhood();

        var neighbors = Enumerable.Range(0, 50).Select(_ => neighborhood.RandomMove(solution).ShouldNotBeNull().Apply(solution).Genotype);

        neighbors.Distinct().ShouldBe([6, 7, 8, 9], ignoreOrder: true);
    }

    [Fact]
    public void RandomMoveWithOutReplacement_ReturnsEveryMoveOnceInRandomOrder()
    {
        var problem = CreateProblem(moveCount: 20);
        var solution = problem.EmptySolution();
        int[] listed = [.. problem.LocalNeighbourhood().Moves(solution).Select(move => move.Apply(solution).Genotype)];

        int[] shuffled = [
            .. problem.LocalNeighbourhood().RandomMoveWithOutReplacement(solution).Select(move => move.Apply(solution).Genotype)
        ];

        shuffled.ShouldBe(listed, ignoreOrder: true);
        shuffled.ShouldNotBe(listed);
    }

    // The solution 5 scores 50 and the move adds 1, so its neighbor 6 scores 60.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ObjectiveValueIncrement_IsTheChangeOfTheObjectiveValue(bool withScores)
    {
        var problem = CreateProblem(
            moveCount: 1,
            evaluator: withScores ? new ProblemEvaluator<int>() : RepeatingEvaluator.Create(new ProblemEvaluator<int>(), repetitions: 1));
        var solution = problem.EmptySolution();
        var move = problem.LocalNeighbourhood().Moves(solution).ShouldHaveSingleItem();

        move.ObjectiveValueIncrement(solution).ShouldBe(10.0);
        move.Apply(solution).ObjectiveValue.ShouldBe(solution.ObjectiveValue + 10.0);
    }

    // The limit keeps its last evaluation back from scores, so the neighbor is evaluated in full.
    [Fact]
    public void ObjectiveValueIncrement_WithoutAScoreLeft_EvaluatesTheNeighbor()
    {
        var problem = CreateProblem(moveCount: 1, evaluator: new ProblemEvaluator<int>().LimitEvaluations(2));
        var solution = problem.EmptySolution();

        problem.LocalNeighbourhood().Moves(solution).ShouldHaveSingleItem().ObjectiveValueIncrement(solution).ShouldBe(10.0);
    }

    // The score belongs to the solution 5. The solution 7 is evaluated in full instead, and the result is the same.
    [Fact]
    public void ObjectiveValueIncrement_OfAnotherSolution_IsTheChangeForThatSolution()
    {
        var problem = CreateProblem(moveCount: 1);
        var move = problem.LocalNeighbourhood().Moves(problem.EmptySolution()).ShouldHaveSingleItem();

        move.ObjectiveValueIncrement(new RoarNetSolution<int>(7, problem)).ShouldBe(10.0);
    }

    [Fact]
    public void ObjectiveValueIncrement_OfASolutionWithoutObjectiveValue_ReturnsNull()
    {
        var problem = CreateProblem(moveCount: 1);
        var solution = new UnevaluatedSolution(5);
        var move = problem.LocalNeighbourhood().Moves(solution).ShouldHaveSingleItem();

        move.ObjectiveValueIncrement(solution).ShouldBeNull();
    }

    private static RoarNetProblem<int, UnrestrictedSearchSpace<int>, TenfoldProblem> CreateProblem(
        int moveCount, bool withMutator = true, IOperator<Evaluation, int>? evaluator = null)
    {
        var moves = new RoarNetMoveOperators<int>(new AdditionNeighborhood(moveCount), withMutator ? new AdditionMutator(moveCount) : null);
        return new(new TenfoldProblem(), evaluator ?? new ProblemEvaluator<int>(), new ProblemEvaluator<int>(), moves, moves, moves,
            new FiveCreator(), new FiveCreator(), new FiveCreator(), RandomNumberGenerator.Create(1), ResolutionScope.Create());
    }

    private sealed record UnevaluatedSolution(int Genotype) : IRoarNetSolution<int>
    {
        public double? LowerBound => null;
        public double? ObjectiveValue => null;
        public IRoarNetSolution<int> Copy() => this;
    }

    private readonly record struct AdditionMove(int Summand) : IMove<int>
    {
        public int Apply(int candidate) => candidate + Summand;
    }

    // Adds a number from 1 to MoveCount.
    private sealed record AdditionMutator(int MoveCount) : MoveMutator<int, AdditionMove>
    {
        public override bool TryDrawMove(int current, IRandomNumberGenerator random, out AdditionMove move)
        {
            move = MoveCount == 0 ? default : new AdditionMove(random.NextInt(1, MoveCount, inclusiveHigh: true));
            return MoveCount > 0;
        }
    }

    // Lists the additions of 1 to MoveCount.
    private sealed record AdditionNeighborhood(int MoveCount) : MoveNeighborhood<int, AdditionMove>
    {
        public override IEnumerable<AdditionMove> ListMoves(int current)
        {
            return Enumerable.Range(1, MoveCount).Select(static summand => new AdditionMove(summand));
        }
    }

    private sealed class TenfoldProblem()
        : SingleSolutionProblem<TenfoldProblem, int, UnrestrictedSearchSpace<int>>(
            SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance),
          IScoresMoves<int, AdditionMove>
    {
        public IReadOnlyList<ObjectiveVector> ScoreMoves(int current, ObjectiveVector quality, IReadOnlyList<AdditionMove> moves)
        {
            return moves.Select(move => new ObjectiveVector(quality[0] + (10.0 * move.Summand))).ToArray();
        }

        public override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default) => 10.0 * candidate;
    }

    private sealed record FiveCreator : SingleCandidateCreator<int>
    {
        public override int CreateCandidate(IRandomNumberGenerator random) => 5;
    }
}
