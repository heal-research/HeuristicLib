using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Numerics;

public sealed class NDArraySpecs
{
    [Fact]
    public void ArraysAreCreatedFromScalarsVectorsRowsAndBlocks()
    {
        var gain = NDArray.Scalar(2.0);
        var vector = new NDArray<double>([1, 2, 3]);
        var matrix = new NDArray<double>([2, 3], [1, 2, 3, 4, 5, 6]);
        var fromRows = NDArray.FromRows<double>([[1, 2, 3], [4, 5, 6]]);
        var fromArray = NDArray.FromArray(new double[,] { { 1, 2, 3 }, { 4, 5, 6 } });

        gain.GetScalar().ShouldBe(2.0);
        vector.Shape.ShouldBe([3]);
        fromRows.ShouldBe(matrix);
        fromArray.ShouldBe(matrix);
    }

    [Fact]
    public void ElementsAndRowsAreSelectedByIndex()
    {
        var matrix = new NDArray<double>([2, 3], [1, 2, 3, 4, 5, 6]);

        var element = matrix[1, 2];
        var lastElement = matrix[^1, ^1];
        var lastRows = matrix[^1..];
        var sameRows = matrix.Slice(start: 1, count: 1);
        var lastRow = matrix.GetSubarray(^1);

        element.ShouldBe(6);
        lastElement.ShouldBe(6);
        lastRows.Shape.ShouldBe([1, 3]);
        sameRows.ShouldBe(lastRows);
        lastRow.ShouldBe(new NDArray<double>([4, 5, 6]));
    }

    [Fact]
    public void AColumnOfAMatrixIsViewedAndThenKept()
    {
        var matrix = new NDArray<double>([2, 3], [1, 2, 3, 4, 5, 6]);

        var view = matrix.AsTensorSpan()[.., 1..2];
        var column = NDArray.CopyFrom(view).Reshape([2]);

        column.ShouldBe(new NDArray<double>([2, 5]));
    }
}
