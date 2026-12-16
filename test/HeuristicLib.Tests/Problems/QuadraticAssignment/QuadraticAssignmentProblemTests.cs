using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.QuadraticAssignment;

namespace HEAL.HeuristicLib.Tests.Problems.QuadraticAssignment;

public class QuadraticAssignmentProblemTests
{
    // Swapping the two facilities reverses the directed distances for both flows.
    [Theory]
    [InlineData(new[] { 0, 1 }, 1 * 10 + 2 * 20)]
    [InlineData(new[] { 1, 0 }, 1 * 20 + 2 * 10)]
    public void Evaluate_WeightsDistancesByDirectedFlow(int[] assignment, double expected)
    {
        var flows = new RealMatrix(new double[,] { { 0, 1 }, { 2, 0 } });
        var distances = new RealMatrix(new double[,] { { 0, 10 }, { 20, 0 } });
        var data = new QuadraticAssignmentProblemData(flows, distances);
        var problem = new QuadraticAssignmentProblem(data);

        problem.ProblemData.ShouldBeSameAs(data);
        problem.Evaluate(Permutation.Create(assignment), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)expected);
    }
}
