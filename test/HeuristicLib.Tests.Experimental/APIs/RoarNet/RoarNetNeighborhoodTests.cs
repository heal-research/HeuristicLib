using HEAL.HeuristicLib.APIs.RoarNet;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Neighborhoods;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experimental.APIs.RoarNet;

public sealed class RoarNetNeighborhoodTests
{
    [Fact]
    public void RandomMove_OfASolutionWithoutMoves_ReturnsNull()
    {
        var problem = CreateProblem(new AdditionNeighborhood(MoveCount: 0));

        problem.LocalNeighbourhood().RandomMove(problem.EmptySolution()).ShouldBeNull();
    }

    [Fact]
    public void RandomMove_ReturnsAMoveOfTheNeighborhood()
    {
        var problem = CreateProblem(new AdditionNeighborhood(MoveCount: 1));
        var solution = problem.EmptySolution();

        problem.LocalNeighbourhood().RandomMove(solution).ShouldNotBeNull().Apply(solution).Genotype.ShouldBe(6);
    }

    // The solution 5 scores 50 and the move adds 1, so its neighbor 6 scores 60.
    [Fact]
    public void ObjectiveValueIncrement_IsTheChangeOfTheObjectiveValue()
    {
        var problem = CreateProblem(new AdditionNeighborhood(MoveCount: 1));
        var solution = problem.EmptySolution();
        var move = problem.LocalNeighbourhood().Moves(solution).ShouldHaveSingleItem();

        move.ObjectiveValueIncrement(solution).ShouldBe(10.0);
        move.Apply(solution).ObjectiveValue.ShouldBe(solution.ObjectiveValue + 10.0);
    }

    [Fact]
    public void ObjectiveValueIncrement_OfASolutionWithoutObjectiveValue_ReturnsNull()
    {
        var problem = CreateProblem(new AdditionNeighborhood(MoveCount: 1));
        var solution = new UnevaluatedSolution(5);
        var move = problem.LocalNeighbourhood().Moves(solution).ShouldHaveSingleItem();

        move.ObjectiveValueIncrement(solution).ShouldBeNull();
    }

    private static RoarNetProblem<int, UnrestrictedSearchSpace<int>, TenfoldProblem, int, int, int> CreateProblem(AdditionNeighborhood neighborhood)
    {
        return new(new TenfoldProblem(), new ProblemEvaluator<int>(), new ProblemEvaluator<int>(), neighborhood, neighborhood, neighborhood,
            new FiveCreator(), new FiveCreator(), new FiveCreator(), RandomNumberGenerator.Create(1), ResolutionScope.Create());
    }

    private sealed record UnevaluatedSolution(int Genotype) : IRoarNetSolution<int>
    {
        public double? LowerBound => null;
        public double? ObjectiveValue => null;
        public IRoarNetSolution<int> Copy() => this;
    }

    // The moves 1 to MoveCount add their number.
    private sealed record AdditionNeighborhood(int MoveCount) : Neighborhood<int, UnrestrictedSearchSpace<int>, TenfoldProblem, int>
    {
        public override IEnumerable<int> Moves(int candidate, IRandomNumberGenerator random, UnrestrictedSearchSpace<int> searchSpace, TenfoldProblem problem) => Enumerable.Range(1, MoveCount);

        public override int Apply(int candidate, int move, IRandomNumberGenerator random, UnrestrictedSearchSpace<int> searchSpace, TenfoldProblem problem) => candidate + move;
    }

    private sealed class TenfoldProblem() : SingleSolutionProblem<TenfoldProblem, int, UnrestrictedSearchSpace<int>>(SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance)
    {
        public override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default) => 10.0 * candidate;
    }

    private sealed record FiveCreator : SingleCandidateCreator<int>
    {
        public override int CreateCandidate(IRandomNumberGenerator random) => 5;
    }
}
