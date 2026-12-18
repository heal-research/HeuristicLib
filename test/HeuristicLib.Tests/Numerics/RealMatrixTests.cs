using CsCheck;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class RealMatrixTests
{
    private static readonly RealMatrix Wide = new(new double[,] { { 1, 2, 3 }, { 4, 5, 6 } });

    [Fact]
    public void Constructor_CopiesRowsAndColumns()
    {
        double[,] elements = { { 1, 2, 3 }, { 4, 5, 6 } };
        var matrix = new RealMatrix(elements);

        elements[0, 1] = 99;

        (matrix.Rows, matrix.Columns).ShouldBe((2, 3));
        matrix[0, 1].ShouldBe(2);
        matrix[1, 0].ShouldBe(4);
    }

    // The rows start at index 1 and the columns at index -2, so reading from index zero would fail or shift the elements.
    [Fact]
    public void Constructor_ReadsArraysWhoseIndicesDoNotStartAtZero()
    {
        var elements = (double[,])Array.CreateInstance(typeof(double), [2, 3], [1, -2]);
        for (var row = 0; row < 2; row++)
        {
            for (var column = 0; column < 3; column++)
                elements[row + 1, column - 2] = (3 * row) + column + 1;
        }

        new RealMatrix(elements).ShouldBe(Wide);
    }

    // An empty dimension that starts at int.MinValue ends one below it, which wraps around to int.MaxValue.
    [Theory]
    [InlineData(1, 0, 0, int.MinValue)]
    [InlineData(0, 1, int.MinValue, 0)]
    public void Constructor_KeepsTheShapeOfEmptyArraysWhoseIndicesStartAtTheSmallestInteger(int rows, int columns, int firstRow, int firstColumn)
    {
        var elements = (double[,])Array.CreateInstance(typeof(double), [rows, columns], [firstRow, firstColumn]);

        var matrix = new RealMatrix(elements);

        (matrix.Rows, matrix.Columns).ShouldBe((rows, columns));
        Enumerable.Range(0, rows).Select(row => matrix.GetRow(row).Length).ShouldAllBe(length => length == 0);
    }

    [Fact]
    public void FromOwnedArray_TakesOneRowAfterTheOther()
    {
        RealMatrix.FromOwnedArray(2, 3, [1, 2, 3, 4, 5, 6]).ShouldBe(Wide);
    }

    [Theory]
    [InlineData(2, 3, 5)]
    [InlineData(2, 3, 7)]
    [InlineData(-1, -1, 1)]
    [InlineData(65536, 65536, 0)]
    public void FromOwnedArray_WithAnotherNumberOfElements_Throws(int rows, int columns, int length)
    {
        Should.Throw<ArgumentException>(() => RealMatrix.FromOwnedArray(rows, columns, new double[length]));
    }

    // Invalid columns can reach a neighboring row, and large row offsets can wrap into the backing array.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(2, 0)]
    [InlineData(1431655766, 0)]
    [InlineData(-1431655765, 0)]
    [InlineData(1, -1)]
    [InlineData(0, 3)]
    public void Indexer_OutsideTheMatrix_Throws(int row, int column)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Wide[row, column]);
    }

    [Fact]
    public void GetRowAndGetColumn_ReturnTheirElements()
    {
        Wide.GetRow(1).ToArray().ShouldBe([4.0, 5.0, 6.0]);
        Wide.GetColumn(1).ToArray().ShouldBe([2.0, 5.0]);
    }

    // row: in the matrix for 0 <= row < 2. Times three columns, 1431655766 wraps around to the element index 2.
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(1431655766)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void GetRow_OutsideTheMatrix_Throws(int row)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Wide.GetRow(row).ToArray());
    }

    // Without columns, every row starts at element index zero, so only the number of rows tells which rows exist.
    [Fact]
    public void GetRow_OfAMatrixWithoutColumns_ChecksTheRow()
    {
        var matrix = new RealMatrix(new double[2, 0]);

        matrix.GetRow(1).Length.ShouldBe(0);
        Should.Throw<ArgumentOutOfRangeException>(() => matrix.GetRow(2).ToArray());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void GetColumn_OutsideTheMatrix_Throws(int column)
    {
        Should.Throw<Exception>(() => Wide.GetColumn(column).ToArray());
    }

    [Fact]
    public void Identity_HasOnesOnTheDiagonal()
    {
        RealMatrix.Identity(2).ShouldBe(new RealMatrix(new double[,] { { 1, 0 }, { 0, 1 } }));
        RealMatrix.Identity(0).ShouldBe(new RealMatrix(new double[0, 0]));
    }

    // The number of elements, 65536 squared, wraps around to zero in 32 bits.
    [Fact]
    public void Operations_WithTooManyElements_FailOnTheSize()
    {
        Should.Throw<OverflowException>(() => RealMatrix.Identity(65536));
        Should.Throw<OverflowException>(() => new RealMatrix(new double[65536, 0]) * new RealMatrix(new double[0, 65536]));
    }

    [Fact]
    public void Transpose_ExchangesRowsAndColumns()
    {
        Wide.Transpose().ShouldBe(new RealMatrix(new double[,] { { 1, 4 }, { 2, 5 }, { 3, 6 } }));
    }

    [Fact]
    public void AddAndSubtract_CombineMatchingElements()
    {
        var other = new RealMatrix(new double[,] { { 10, 20, 30 }, { 40, 50, 60 } });

        (Wide + other).ShouldBe(new RealMatrix(new double[,] { { 11, 22, 33 }, { 44, 55, 66 } }));
        (other - Wide).ShouldBe(new RealMatrix(new double[,] { { 9, 18, 27 }, { 36, 45, 54 } }));
    }

    // An equal number of elements is not enough, and a matrix with one element is not broadcast.
    [Theory]
    [InlineData(3, 2)]
    [InlineData(1, 1)]
    public void AddAndSubtract_OfAnotherShape_Throw(int rows, int columns)
    {
        var other = new RealMatrix(new double[rows, columns]);

        Should.Throw<ArgumentException>(() => Wide + other);
        Should.Throw<ArgumentException>(() => Wide - other);
    }

    [Fact]
    public void ScalarOperators_ApplyToEveryElement()
    {
        var doubled = new RealMatrix(new double[,] { { 2, 4, 6 }, { 8, 10, 12 } });

        (Wide * 2).ShouldBe(doubled);
        (2 * Wide).ShouldBe(doubled);
        (doubled / 2).ShouldBe(Wide);
    }

    // Worked out by hand. The order of the factors changes even the shape of the product.
    [Fact]
    public void Multiply_ComputesTheMatrixProduct()
    {
        var tall = new RealMatrix(new double[,] { { 1, 0 }, { 2, 1 }, { 0, 3 } });

        (Wide * tall).ShouldBe(new RealMatrix(new double[,] { { 5, 11 }, { 14, 23 } }));
        (tall * Wide).ShouldBe(new RealMatrix(new double[,] { { 1, 2, 3 }, { 6, 9, 12 }, { 12, 15, 18 } }));
    }

    [Fact]
    public void Multiply_OverAnEmptyDimension_GivesZeros()
    {
        (new RealMatrix(new double[2, 0]) * new RealMatrix(new double[0, 3])).ShouldBe(new RealMatrix(new double[2, 3]));
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(4, 2)]
    [InlineData(1, 1)]
    public void Multiply_WithoutARowForEachColumn_Throws(int rows, int columns)
    {
        Should.Throw<ArgumentException>(() => Wide * new RealMatrix(new double[rows, columns]));
    }

    [Fact]
    public void Equality_ComparesShapeAndElements()
    {
        var same = new RealMatrix(new double[,] { { 1, 2, 3 }, { 4, 5, 6 } });

        (Wide == same).ShouldBeTrue();
        same.GetHashCode().ShouldBe(Wide.GetHashCode());
        (Wide != new RealMatrix(new double[,] { { 1, 2, 3 }, { 4, 5, 7 } })).ShouldBeTrue();
        (Wide != new RealMatrix(new double[,] { { 1, 2 }, { 3, 4 }, { 5, 6 } })).ShouldBeTrue();
        (new RealMatrix(new double[0, 2]) != new RealMatrix(new double[0, 3])).ShouldBeTrue();
        (Wide == null).ShouldBeFalse();
    }

    // The characteristic polynomial is (2 - x)(x - 1)(x - 11).
    [Fact]
    public void DecomposeSymmetric_OrdersEigenvaluesAndPutsTheirEigenvectorsInColumns()
    {
        var (eigenvalues, eigenvectors) = new RealMatrix(new double[,] { { 2, 0, 0 }, { 0, 3, 4 }, { 0, 4, 9 } }).DecomposeSymmetric();

        eigenvalues.ShouldBe([1.0, 2.0, 11.0], 1e-14);
        ShouldBeUpToSign(Column(eigenvectors, 0), [0, 2 / Math.Sqrt(5), -1 / Math.Sqrt(5)]);
        ShouldBeUpToSign(Column(eigenvectors, 1), [1, 0, 0]);
        ShouldBeUpToSign(Column(eigenvectors, 2), [0, 1 / Math.Sqrt(5), 2 / Math.Sqrt(5)]);
    }

    // Both defining properties: A v = λ v for every pair, and eigenvectors that are orthogonal and have length one.
    [Fact]
    public void DecomposeSymmetric_SolvesTheEigenvalueProblem()
    {
        Gen.Int[1, 6].SelectMany(size => Gen.Double[-10, 10].Array[size * size].Select(elements => Symmetric(size, elements))).Sample(matrix =>
        {
            var (eigenvalues, eigenvectors) = matrix.DecomposeSymmetric();

            eigenvalues.ShouldBeInOrder();
            for (var i = 0; i < matrix.Rows; i++)
            {
                var eigenvector = Column(eigenvectors, i);
                (matrix * eigenvector).ShouldBe(eigenvalues[i] * eigenvector, 1e-12);
                (eigenvectors.Transpose() * eigenvector).ShouldBe(Enumerable.Range(0, matrix.Rows).Select(j => i == j ? 1.0 : 0.0), 1e-13);
            }
        }, seed: "0000000000000");
    }

    [Theory]
    [InlineData(99)]
    [InlineData(double.NaN)]
    public void DecomposeSymmetric_IgnoresTheElementsAboveTheDiagonal(double above)
    {
        new RealMatrix(new double[,] { { 2, above }, { 1, 2 } }).DecomposeSymmetric().Eigenvalues.ShouldBe([1.0, 3.0], 1e-14);
    }

    // The matrix with 2 on the diagonal and 1 elsewhere has the eigenvalues 1, 1 and 4. Squares of these elements leave the range of double.
    [Theory]
    [InlineData(double.Epsilon * 1024)]
    [InlineData(1e-300)]
    [InlineData(1e200)]
    [InlineData(1e307)]
    public void DecomposeSymmetric_HandlesElementsOfAnyMagnitude(double unit)
    {
        var matrix = new RealMatrix(new[,] { { 2 * unit, unit, unit }, { unit, 2 * unit, unit }, { unit, unit, 2 * unit } });

        var (eigenvalues, _) = matrix.DecomposeSymmetric();

        eigenvalues.Select(value => value / unit).ShouldBe([1.0, 1.0, 4.0], 1e-14);
    }

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(1, double.NaN)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(1, double.NegativeInfinity)]
    public void DecomposeSymmetric_WithAnElementThatIsNotFinite_ReturnsNaN(double diagonal, double below)
    {
        var (eigenvalues, eigenvectors) = new RealMatrix(new[,] { { diagonal, below }, { below, 1 } }).DecomposeSymmetric();

        eigenvalues.ShouldBe([double.NaN, double.NaN]);
        eigenvectors.ShouldBe(new RealMatrix(new[,] { { double.NaN, double.NaN }, { double.NaN, double.NaN } }));
    }

    [Fact]
    public void DecomposeSymmetric_HandlesEmptyAndZeroMatrices()
    {
        new RealMatrix(new double[0, 0]).DecomposeSymmetric().ShouldBe(new([], RealMatrix.Identity(0)));
        new RealMatrix(new double[2, 2]).DecomposeSymmetric().Eigenvalues.ShouldBe([0.0, 0.0]);
    }

    [Fact]
    public void DecomposeSymmetric_OfAMatrixThatIsNotSquare_Throws()
    {
        Should.Throw<InvalidOperationException>(() => Wide.DecomposeSymmetric());
    }

    private static RealMatrix Symmetric(int size, double[] elements)
    {
        return RealMatrix.FromOwnedArray(size, size, [.. elements.Select((_, i) => elements[(Math.Max(i / size, i % size) * size) + Math.Min(i / size, i % size)])]);
    }

    private static RealVector Column(RealMatrix matrix, int column)
    {
        return new(matrix.GetColumn(column).ToArray());
    }

    private static void ShouldBeUpToSign(RealVector actual, RealVector expected)
    {
        (Math.Sign(actual.Dot(expected)) * actual).ShouldBe(expected, 1e-14);
    }
}
