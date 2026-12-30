using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.QuadraticAssignment;

namespace HEAL.HeuristicLib.Tests.QuadraticAssignment;

public class QuadraticAssignmentMoveScoreTests
{
    // The full evaluation is the independent expected result. Integer flows and distances keep both sums exact, and both
    // matrices are asymmetric with values on the diagonal. Lengths: 1 has no swap that changes anything, 2 has no other
    // facility, 6 has several.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void SwapScores_EqualTheFullEvaluation(int size)
    {
        var random = RandomNumberGenerator.Create(42);
        var problem = new QuadraticAssignmentProblem(new QuadraticAssignmentProblemData(
            Matrix(random.Fork("flows")), Matrix(random.Fork("distances"))));
        var assignment = random.Fork("assignment").NextPermutation(size);
        var cost = problem.Evaluate(assignment, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken);
        var moves = Enumerable.Range(0, size)
            .SelectMany(first => Enumerable.Range(0, size).Select(second => new SwapMove(first, second)))
            .ToArray();

        var scores = problem.ScoreMoves(assignment, cost, moves);

        scores.ShouldBe(moves.Select(move => problem.Evaluate(
            move.Apply(assignment), RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken)));

        RealMatrix Matrix(IRandomNumberGenerator values)
        {
            var matrix = new double[size, size];
            for (var i = 0; i < size; i++)
            {
                for (var j = 0; j < size; j++)
                    matrix[i, j] = values.NextInt(100);
            }

            return new RealMatrix(matrix);
        }
    }
}
