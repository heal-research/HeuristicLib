namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class ArrayShapeTests
{
    public static TheoryData<ArrayShape, int, int, string> Shapes => new()
    {
        { default, 0, 1, "[]" },
        { [0], 1, 0, "[0]" },
        { [1], 1, 1, "[1]" },
        { [64], 1, 64, "[64]" },
        { [12, 8], 2, 96, "[12, 8]" },
        { [5, 0], 2, 0, "[5, 0]" },
        { [0, 5], 2, 0, "[0, 5]" },
        { [2, 3, 4, 5], 4, 120, "[2, 3, 4, 5]" }
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Shape_CountsItsDimensionsAndElements(ArrayShape shape, int rank, int elementCount, string text)
    {
        shape.Rank.ShouldBe(rank);
        shape.ElementCount.ShouldBe(elementCount);
        shape.ToString().ShouldBe(text);
    }

    [Fact]
    public void DefaultValue_IsTheScalarShape()
    {
        ArrayShape scalar = [];

        scalar.ShouldBe(default);
        scalar.GetHashCode().ShouldBe(default(ArrayShape).GetHashCode());
    }

    [Fact]
    public void Range_SelectsDimensionsAtAnyPosition()
    {
        ArrayShape shape = [2, 3, 4, 5];

        shape[1..].ShouldBe([3, 4, 5]);
        shape[..^1].ShouldBe([2, 3, 4]);
        shape[1..3].ShouldBe([3, 4]);
        shape[4..].ShouldBe([]);
        Should.Throw<ArgumentOutOfRangeException>(() => shape[5..]);
        Should.Throw<ArgumentOutOfRangeException>(() => default(ArrayShape)[1..]);
    }

    [Fact]
    public void Dimensions_AreReadByIndexAndByEnumeration()
    {
        ArrayShape valueShape = [12, 8];

        (valueShape[0], valueShape[1]).ShouldBe((12, 8));
        ArrayShape withRows = [100, .. valueShape];
        withRows.ShouldBe([100, 12, 8]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Indexer_OutsideTheRank_Throws(int axis)
    {
        ArrayShape shape = [12, 8];

        Should.Throw<ArgumentOutOfRangeException>(() => shape[axis]);
    }

    [Fact]
    public void Equality_ComparesEveryDimensionAndTheRank()
    {
        ArrayShape shape = [2, 3, 4];

        shape.ShouldBe([2, 3, 4]);
        shape.GetHashCode().ShouldBe(ArrayShape.Create([2, 3, 4]).GetHashCode());
        ArrayShape[] others = [[5, 3, 4], [2, 5, 4], [2, 3, 5], [2, 3], [2, 12], [24], []];
        others.ShouldAllBe(other => other != shape);
    }

    // The rank tells a scalar from a vector without elements, whose only dimension is the default integer.
    [Fact]
    public void Equality_SeparatesAScalarFromShortVectors()
    {
        ArrayShape scalar = [];

        scalar.ShouldNotBe([0]);
        scalar.ShouldNotBe([1]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Create_WithANegativeDimension_Throws(int dimension)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ArrayShape.Create([dimension]));
        Should.Throw<ArgumentOutOfRangeException>(() => ArrayShape.Create([0, dimension]));
    }

    // element count: valid up to int.MaxValue. The products wrap around to 0 for 2^32 and, in 64 bits, for 2^64.
    // A dimension of zero does not hide the others, because a slice or a row would then have an invalid shape.
    [Theory]
    [InlineData(65536, 32768)]
    [InlineData(65536, 65536)]
    [InlineData(65536, 65536, 65536, 65536)]
    [InlineData(int.MaxValue, 2)]
    [InlineData(0, 65536, 65536)]
    public void Create_WithTooManyElements_Throws(params int[] dimensions)
    {
        Should.Throw<ArgumentException>(() => ArrayShape.Create(dimensions));
    }

    [Fact]
    public void Create_AcceptsTheLargestElementCount()
    {
        ArrayShape shape = [1, int.MaxValue];

        shape.ElementCount.ShouldBe(int.MaxValue);
    }
}
