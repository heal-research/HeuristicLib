using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.QuadraticAssignment;

namespace HEAL.HeuristicLib.Tests.Problems.QuadraticAssignment;

public class QuadraticAssignmentProblemDataTests
{
    [Fact]
    public void Constructor_ExposesBothMatricesAndPreservesRowAndColumnOrder()
    {
        var flows = new RealMatrix(new double[,] { { 0, 1 }, { 2, 3 } });
        var distances = new RealMatrix(new double[,] { { 0, 4 }, { 5, 6 } });

        var data = new QuadraticAssignmentProblemData(flows, distances);

        data.Size.ShouldBe(2);
        data.Flows.ShouldBe(flows);
        data.Distances.ShouldBe(distances);
        data.GetFlow(1, 0).ShouldBe(2);
        data.GetFlow(1, 1).ShouldBe(3);
        data.GetDistance(0, 1).ShouldBe(4);
        data.GetDistance(1, 0).ShouldBe(5);
    }

    [Fact]
    public void Equality_ComparesFlowsAndDistances()
    {
        var a = new QuadraticAssignmentProblemData(
            new RealMatrix(new double[,] { { 0, 1 }, { 2, 3 } }),
            new RealMatrix(new double[,] { { 0, 4 }, { 5, 6 } }));
        var same = new QuadraticAssignmentProblemData(
            new RealMatrix(new double[,] { { 0, 1 }, { 2, 3 } }),
            new RealMatrix(new double[,] { { 0, 4 }, { 5, 6 } }));
        var different = new QuadraticAssignmentProblemData(
            new RealMatrix(new double[,] { { 0, 1 }, { 2, 3 } }),
            new RealMatrix(new double[,] { { 0, 4 }, { 5, 7 } }));

        a.ShouldBe(same);
        a.GetHashCode().ShouldBe(same.GetHashCode());
        a.ShouldNotBe(different);
    }

    // Both matrices must be square and have the same size.
    [Theory]
    [InlineData(1, 2, 1, 1, "flows", "must be square")]
    [InlineData(1, 1, 2, 1, "distances", "must be square")]
    [InlineData(1, 1, 2, 2, "distances", "same size")]
    public void Constructor_RejectsInvalidDimensions(int flowRows, int flowColumns, int distanceRows, int distanceColumns, string parameter, string reason)
    {
        var flows = new RealMatrix(new double[flowRows, flowColumns]);
        var distances = new RealMatrix(new double[distanceRows, distanceColumns]);

        var error = Should.Throw<ArgumentException>(() => new QuadraticAssignmentProblemData(flows, distances));

        error.ParamName.ShouldBe(parameter);
        error.Message.ShouldContain(reason);
    }
}
