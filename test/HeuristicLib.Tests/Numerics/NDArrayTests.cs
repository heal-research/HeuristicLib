using System.Numerics.Tensors;
using CsCheck;

namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class NDArrayTests
{
    private static readonly NDArray<double> Matrix = new([2, 3], [1, 2, 3, 4, 5, 6]);

    // Each element is the number formed by its three indices.
    private static readonly NDArray<int> Block = new([2, 2, 3], [0, 1, 2, 10, 11, 12, 100, 101, 102, 110, 111, 112]);

    [Fact]
    public void Constructor_FromValuesAlone_CreatesAVector()
    {
        var vector = new NDArray<double>([1, 2, 3]);

        vector.Shape.ShouldBe([3]);
        (vector.Rank, vector.Length, vector[2]).ShouldBe((1, 3, 3));
        new NDArray<double>([1]).Shape.ShouldBe([1]);
        new NDArray<double>([]).Shape.ShouldBe([0]);
    }

    [Fact]
    public void Constructor_CopiesTheValues()
    {
        double[] values = [1, 2, 3, 4];
        var array = new NDArray<double>([2, 2], values);

        values[1] = 99;

        array[0, 1].ShouldBe(2);
    }

    [Fact]
    public void FromOwnedArray_UsesTheSuppliedStorage()
    {
        double[] values = [1, 2, 3, 4];
        var array = NDArray.FromOwnedArray([2, 2], values);

        values[1] = 99;

        array[0, 1].ShouldBe(99);
    }

    // A scalar has one element, and a dimension of zero leaves none.
    [Theory]
    [InlineData(5, 2, 3)]
    [InlineData(7, 2, 3)]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(1, 0, 3)]
    public void Construction_WithAnotherNumberOfValues_Throws(int count, params int[] dimensions)
    {
        var shape = ArrayShape.Create(dimensions);

        Should.Throw<ArgumentException>(() => new NDArray<double>(shape, new double[count]));
        Should.Throw<ArgumentException>(() => NDArray.FromOwnedArray(shape, new double[count]));
    }

    [Fact]
    public void FromRows_PlacesOneRowAfterTheOther()
    {
        double[][] rows = [[1, 2, 3], [4, 5, 6]];
        var array = NDArray.FromRows(rows);

        rows[0][0] = 99;

        array.ShouldBe(Matrix);
        NDArray.FromRows<double>([[], []]).Shape.ShouldBe([2, 0]);
    }

    [Fact]
    public void FromRows_WithoutACommonLength_Throws()
    {
        Should.Throw<ArgumentException>(() => NDArray.FromRows<double>([]));
        Should.Throw<ArgumentException>(() => NDArray.FromRows<double>([[1, 2], [3]])).Message.ShouldContain("Row 1");
        Should.Throw<ArgumentException>(() => NDArray.FromRows<double>([[1], [2, 3]]));
    }

    [Fact]
    public void FromArray_KeepsTheDimensionsAndTheirOrder()
    {
        var block = new int[2, 2, 3];
        for (var i = 0; i < 2; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                for (var k = 0; k < 3; k++)
                    block[i, j, k] = (100 * i) + (10 * j) + k;
            }
        }

        NDArray.FromArray(block).ShouldBe(Block);
        NDArray.FromArray(new double[,] { { 1, 2, 3 }, { 4, 5, 6 } }).ShouldBe(Matrix);
        NDArray.FromArray(new string[,] { { "a" }, { "b" } }).ShouldBe(new NDArray<string>([2, 1], ["a", "b"]));
        NDArray.FromArray(new double[0, 3]).Shape.ShouldBe([0, 3]);
        NDArray.FromArray(new double[2, 0, 3]).Shape.ShouldBe([2, 0, 3]);
    }

    [Fact]
    public void FromArray_CopiesTheValues()
    {
        double[,] values = { { 1, 2, 3 }, { 4, 5, 6 } };
        var array = NDArray.FromArray(values);

        values[0, 0] = 99;

        array.ShouldBe(Matrix);
    }

    // The rows start at index 1 and the columns at index -2, so reading from index zero would fail or shift the elements.
    [Fact]
    public void FromArray_ReadsArraysWhoseIndicesDoNotStartAtZero()
    {
        var values = (double[,])Array.CreateInstance(typeof(double), [2, 3], [1, -2]);
        for (var row = 0; row < 2; row++)
        {
            for (var column = 0; column < 3; column++)
                values[row + 1, column - 2] = (3 * row) + column + 1;
        }

        NDArray.FromArray(values).ShouldBe(Matrix);
    }

    [Fact]
    public void Scalar_HoldsOneElementWithoutADimension()
    {
        var scalar = NDArray.Scalar(2.5);

        scalar.Shape.ShouldBe([]);
        scalar.Length.ShouldBe(1);
        scalar.GetScalar().ShouldBe(2.5);
        scalar.AsSpan().ToArray().ShouldBe([2.5]);
    }

    // A tensor span would show a scalar as a vector without elements.
    [Fact]
    public void Scalar_HasNoAxisToSelectFromAndNoTensorSpan()
    {
        var scalar = NDArray.Scalar(2.5);

        Should.Throw<InvalidOperationException>(() => scalar[..]);
        Should.Throw<InvalidOperationException>(() => scalar.Slice(0, 0));
        Should.Throw<InvalidOperationException>(() => scalar.GetSubarray(0));
        Should.Throw<InvalidOperationException>(() => { scalar.AsTensorSpan(); });
        Should.Throw<ArgumentException>(() => scalar[0]);
    }

    [Fact]
    public void GetScalar_OfAnArrayWithDimensions_Throws()
    {
        Should.Throw<InvalidOperationException>(() => new NDArray<double>([1.0]).GetScalar());
    }

    [Fact]
    public void Indexer_ReadsOneElementFromEveryDimension()
    {
        ReadOnlySpan<int> position = [1, 0, 2];

        Block[1, 0, 2].ShouldBe(102);
        Block[position].ShouldBe(102);
        Block[^1, 0, ^3].ShouldBe(100);
        Block[0, ^1, 1].ShouldBe(11);
    }

    [Fact]
    public void Indexer_WithAnotherNumberOfIndices_Throws()
    {
        Should.Throw<ArgumentException>(() => Matrix[1]);
        Should.Throw<ArgumentException>(() => Matrix[^1]);
        Should.Throw<ArgumentException>(() => Matrix[0, 0, 0]);
    }

    // An invalid last index would reach a neighboring row, and a large first index would wrap into the array.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(2, 0)]
    [InlineData(1431655766, 0)]
    [InlineData(int.MinValue, 0)]
    [InlineData(1, -1)]
    [InlineData(0, 3)]
    public void Indexer_OutsideADimension_Throws(int row, int column)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Matrix[row, column]);
    }

    // ^0 is the end of a dimension, not an element.
    [Fact]
    public void Indexer_FromTheEndOutsideADimension_Throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Matrix[^0, 0]);
        Should.Throw<ArgumentOutOfRangeException>(() => Matrix[0, ^4]);
    }

    // The matrix has two rows but six elements. Ranges count rows.
    [Fact]
    public void Range_SelectsAlongTheFirstAxisAndKeepsTheRank()
    {
        Matrix[^1..].ShouldBe(new NDArray<double>([1, 3], [4, 5, 6]));
        Matrix[..1].ShouldBe(new NDArray<double>([1, 3], [1, 2, 3]));
        Matrix[..].ShouldBe(Matrix);
        Matrix[^0..].Shape.ShouldBe([0, 3]);
        Block[1..][0, 1, 2].ShouldBe(112);
        Should.Throw<ArgumentOutOfRangeException>(() => Matrix[..3]);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(3, 0)]
    [InlineData(1, 2)]
    [InlineData(1, -1)]
    [InlineData(2, int.MaxValue)]
    public void Slice_OutsideTheFirstAxis_Throws(int start, int count)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Matrix.Slice(start, count));
    }

    [Fact]
    public void GetSubarray_DropsTheFirstAxis()
    {
        Matrix.GetSubarray(1).ShouldBe(new NDArray<double>([4, 5, 6]));
        Block.GetSubarray(^1).ShouldBe(new NDArray<int>([2, 3], [100, 101, 102, 110, 111, 112]));
        Block.GetSubarray(1).GetSubarray(0).GetSubarray(2).ShouldBe(NDArray.Scalar(102));
        Should.Throw<ArgumentOutOfRangeException>(() => Matrix.GetSubarray(2));
        Should.Throw<ArgumentOutOfRangeException>(() => Matrix.GetSubarray(^0));
    }

    // Without elements, every row starts at the same position, so only the shape tells which rows exist.
    [Fact]
    public void ArraysWithoutElements_KeepTheirRows()
    {
        var array = new NDArray<double>([5, 0], []);

        array[1..4].Shape.ShouldBe([3, 0]);
        array.GetSubarray(4).Shape.ShouldBe([0]);
        Should.Throw<ArgumentOutOfRangeException>(() => array.GetSubarray(5));
        new NDArray<double>([0, 3], [])[..].Shape.ShouldBe([0, 3]);
    }

    [Fact]
    public void Reshape_KeepsTheOrderOfTheElements()
    {
        var reshaped = Matrix.Reshape([3, 2]);

        reshaped.ShouldBe(new NDArray<double>([3, 2], [1, 2, 3, 4, 5, 6]));
        reshaped[2, 0].ShouldBe(5);
        Matrix[1..].Reshape([3]).ShouldBe(new NDArray<double>([4, 5, 6]));
        Matrix[1..][..].GetSubarray(0)[..1].Reshape([]).GetScalar().ShouldBe(4);
        Should.Throw<ArgumentException>(() => Matrix.Reshape([4]));
    }

    [Fact]
    public void Selections_ShareTheElementsWithTheirSource()
    {
        int[] values = [1, 2, 3, 4, 5, 6];
        var array = NDArray.FromOwnedArray([2, 3], values);
        NDArray<int>[] selections = [array[1..], array.GetSubarray(1), array.Reshape([6])[3..]];

        values[3] = 99;

        selections.Select(selection => selection.AsSpan()[0]).ShouldAllBe(first => first == 99);
    }

    // The expected element is the source value at the row-major position, calculated here from the drawn shape.
    [Fact]
    public void ElementsAndTensorSpans_AgreeWithTheRowMajorPosition()
    {
        var cases =
            from dimensions in Gen.Int[1, 4].Array[3]
            from first in Gen.Int[0, dimensions[0] - 1]
            from second in Gen.Int[0, dimensions[1] - 1]
            from third in Gen.Int[0, dimensions[2] - 1]
            select (dimensions, first, second, third);

        cases.Sample(item =>
        {
            var (dimensions, first, second, third) = item;
            var shape = ArrayShape.Create(dimensions);
            var array = new NDArray<int>(shape, [.. Enumerable.Range(0, shape.ElementCount)]);
            var expected = (((first * dimensions[1]) + second) * dimensions[2]) + third;

            array[first, second, third].ShouldBe(expected);
            array[^(dimensions[0] - first), second, third].ShouldBe(expected);
            array[first..].GetSubarray(0)[second, third].ShouldBe(expected);
            array.AsTensorSpan()[first, second, third].ShouldBe(expected);
        });
    }

    // Tensor spans give a dimension of length one a stride of zero.
    [Fact]
    public void AsTensorSpan_KeepsDimensionsOfLengthOne()
    {
        var column = new NDArray<double>([3, 1], [1, 2, 3]).AsTensorSpan();
        var block = new NDArray<double>([2, 1, 3], [1, 2, 3, 4, 5, 6]).AsTensorSpan();
        var single = new NDArray<double>([7.0]).AsTensorSpan();

        column.Lengths.ToArray().ShouldBe([3, 1]);
        column[2, 0].ShouldBe(3);
        block.Lengths.ToArray().ShouldBe([2, 1, 3]);
        block[1, 0, 2].ShouldBe(6);
        single.Lengths.ToArray().ShouldBe([1]);
        single[0].ShouldBe(7);
    }

    [Fact]
    public void CopyFrom_KeepsASelectionAlongAnotherAxis()
    {
        var column = NDArray.CopyFrom(Matrix.AsTensorSpan()[.., 1..2]);

        column.ShouldBe(new NDArray<double>([2, 1], [2, 5]));
        NDArray.CopyFrom(Block.AsTensorSpan()[.., 1..2, 1..]).ShouldBe(new NDArray<int>([2, 1, 2], [11, 12, 111, 112]));
        NDArray.CopyFrom(Matrix.AsTensorSpan()[.., 1..1]).Shape.ShouldBe([2, 0]);
        Should.Throw<ArgumentException>(() => NDArray.CopyFrom(default(ReadOnlyTensorSpan<double>)));
    }

    [Fact]
    public void ToString_NestsOnePairOfBracketsPerDimension()
    {
        NDArray.Scalar(7).ToString().ShouldBe("7");
        new NDArray<int>([1, 2, 3]).ToString().ShouldBe("[1, 2, 3]");
        Block[1..].ToString().ShouldBe("[[[100, 101, 102], [110, 111, 112]]]");
        Block.ToString().ShouldBe("[[[0, 1, 2], [10, 11, 12]], [[100, 101, 102], [110, 111, 112]]]");
        new NDArray<int>([2, 1, 2, 1], [1, 2, 3, 4]).ToString().ShouldBe("[[[[1], [2]]], [[[3], [4]]]]");
        new NDArray<string>([2, 1], ["a", "b"]).ToString().ShouldBe("[[a], [b]]");
    }

    [Fact]
    public void ToString_WorksForAnyNumberOfDimensions()
    {
        const int rank = 100_000;
        int[] dimensions = [.. Enumerable.Repeat(1, rank - 1), 2];

        var text = new NDArray<int>(ArrayShape.Create(dimensions), [1, 2]).ToString();

        text.ShouldBe($"{new string('[', rank)}1, 2{new string(']', rank)}");
    }

    // The text ends at the first dimension of zero.
    [Theory]
    [InlineData("[]", 0)]
    [InlineData("[]", 0, 3)]
    [InlineData("[[], []]", 2, 0)]
    [InlineData("[[], []]", 2, 0, 3)]
    [InlineData("[[[], []]]", 1, 2, 0)]
    public void ToString_WithoutElements_ShowsTheOuterDimensions(string text, params int[] dimensions)
    {
        new NDArray<int>(ArrayShape.Create(dimensions), []).ToString().ShouldBe(text);
    }

    [Fact]
    public void Equality_ComparesShapeAndVisibleElements()
    {
        var selection = Matrix[1..];
        var copy = new NDArray<double>([1, 3], [4, 5, 6]);

        selection.ShouldBe(copy);
        selection.GetHashCode().ShouldBe(copy.GetHashCode());
        (selection == copy).ShouldBeTrue();
        copy.ShouldNotBe(new NDArray<double>([1, 3], [4, 5, 7]));
        copy.ShouldNotBe(new NDArray<double>([3], [4, 5, 6]));
        new NDArray<double>([0, 3], []).ShouldNotBe(new NDArray<double>([0, 4], []));
        NDArray.Scalar(1.0).ShouldNotBe(new NDArray<double>([1.0]));
    }

    [Fact]
    public void Equality_FollowsTheElementTypeForSpecialValues()
    {
        var first = new NDArray<double>([double.NaN, 0.0]);
        var second = new NDArray<double>([double.NaN, -0.0]);

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }
}
