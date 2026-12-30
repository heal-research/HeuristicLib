using System.Runtime.InteropServices;
using MathNet.Numerics.LinearAlgebra;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>An immutable matrix of real numbers. Two matrices are equal when they have the same shape and elements.</summary>
public sealed class RealMatrix : IEquatable<RealMatrix>
{
    // Row by row.
    private readonly ImmutableArray<double> elements;

    /// <summary>Creates a matrix from a copy of <paramref name="elements"/>, indexed by row and column.</summary>
    public RealMatrix(double[,] elements)
        : this(elements.GetLength(0), elements.GetLength(1), Copy(elements))
    {
    }

    private RealMatrix(int rows, int columns, ImmutableArray<double> elements)
    {
        Rows = rows;
        Columns = columns;
        this.elements = elements;
    }

    public int Rows { get; }

    public int Columns { get; }

    internal ReadOnlySpan<double> AsSpan() => elements.AsSpan();

    public double this[int row, int column]
    {
        get
        {
            // Check both coordinates before flattening so an invalid row cannot wrap into the array.
            if ((uint)column >= (uint)Columns)
                throw new ArgumentOutOfRangeException(nameof(column));
            if ((uint)row >= (uint)Rows)
                throw new ArgumentOutOfRangeException(nameof(row));
            return elements[(row * Columns) + column];
        }
    }

    /// <summary>Returns the elements of a row, in column order, without copying them.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="row"/> is negative or not less than <see cref="Rows"/>.</exception>
    public ReadOnlySpan<double> GetRow(int row)
    {
        // The row is checked before it is multiplied: a large product wraps around into the matrix, and in a matrix
        // without columns every product is zero.
        if ((uint)row >= (uint)Rows)
            throw new ArgumentOutOfRangeException(nameof(row));
        return elements.AsSpan(row * Columns, Columns);
    }

    /// <summary>Copies a column, because its elements are not next to each other.</summary>
    internal ReadOnlySpan<double> GetColumn(int column)
    {
        var values = new double[Rows];
        for (var row = 0; row < values.Length; row++)
            values[row] = this[row, column];
        return values;
    }

    /// <summary>
    /// Creates a matrix backed by <paramref name="elements"/>, which holds one row after the other, without copying it.
    /// The caller transfers ownership of the array and must not mutate it after this method returns.
    /// </summary>
    public static RealMatrix FromOwnedArray(int rows, int columns, double[] elements)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rows);
        ArgumentOutOfRangeException.ThrowIfNegative(columns);
        if (elements.Length != (long)rows * columns)
            throw new ArgumentException($"A matrix of {rows} rows and {columns} columns cannot hold {elements.Length} elements.", nameof(elements));

        return new(rows, columns, ImmutableCollectionsMarshal.AsImmutableArray(elements));
    }

    /// <summary>Creates the square matrix with ones on the diagonal and zeros elsewhere.</summary>
    public static RealMatrix Identity(int size)
    {
        var identity = new double[(long)size * size];
        for (var i = 0; i < size; i++)
            identity[(i * size) + i] = 1;
        return FromOwnedArray(size, size, identity);
    }

    /// <summary>Returns the matrix with rows and columns exchanged.</summary>
    public RealMatrix Transpose()
    {
        var transposed = new double[elements.Length];
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
                transposed[(column * Rows) + row] = elements[(row * Columns) + column];
        }

        return FromOwnedArray(Columns, Rows, transposed);
    }

    /// <summary>Adds two matrices of the same shape element by element.</summary>
    /// <exception cref="ArgumentException">The matrices have different shapes.</exception>
    public static RealMatrix Add(RealMatrix a, RealMatrix b)
    {
        EnsureSameShape(a, b);

        var result = new double[a.elements.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = a.elements[i] + b.elements[i];
        return FromOwnedArray(a.Rows, a.Columns, result);
    }

    /// <summary>Subtracts a matrix from another one of the same shape element by element.</summary>
    /// <exception cref="ArgumentException">The matrices have different shapes.</exception>
    public static RealMatrix Subtract(RealMatrix a, RealMatrix b)
    {
        EnsureSameShape(a, b);

        var result = new double[a.elements.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = a.elements[i] - b.elements[i];
        return FromOwnedArray(a.Rows, a.Columns, result);
    }

    /// <summary>Computes the matrix product, not the product of the single elements.</summary>
    /// <exception cref="ArgumentException">The second matrix does not have one row for each column of the first one.</exception>
    public static RealMatrix Multiply(RealMatrix a, RealMatrix b)
    {
        if (a.Columns != b.Rows)
            throw new ArgumentException($"A matrix with {a.Columns} columns cannot be multiplied by a matrix with {b.Rows} rows.", nameof(b));

        var result = new double[(long)a.Rows * b.Columns];
        for (var i = 0; i < a.Rows; i++)
        {
            // Adds up whole rows of the second matrix, so that both matrices are read in the order they are stored.
            var sums = result.AsSpan(i * b.Columns, b.Columns);
            for (var k = 0; k < a.Columns; k++)
            {
                var factor = a.elements[(i * a.Columns) + k];
                var row = b.GetRow(k);
                for (var j = 0; j < sums.Length; j++)
                    sums[j] += factor * row[j];
            }
        }

        return FromOwnedArray(a.Rows, b.Columns, result);
    }

    public static RealMatrix Multiply(RealMatrix matrix, double factor)
    {
        var result = new double[matrix.elements.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = matrix.elements[i] * factor;
        return FromOwnedArray(matrix.Rows, matrix.Columns, result);
    }

    public static RealMatrix Divide(RealMatrix matrix, double divisor)
    {
        var result = new double[matrix.elements.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = matrix.elements[i] / divisor;
        return FromOwnedArray(matrix.Rows, matrix.Columns, result);
    }

    public static RealMatrix operator +(RealMatrix a, RealMatrix b) => Add(a, b);
    public static RealMatrix operator -(RealMatrix a, RealMatrix b) => Subtract(a, b);
    public static RealMatrix operator *(RealMatrix a, RealMatrix b) => Multiply(a, b);
    public static RealMatrix operator *(RealMatrix matrix, double factor) => Multiply(matrix, factor);
    public static RealMatrix operator *(double factor, RealMatrix matrix) => Multiply(matrix, factor);
    public static RealMatrix operator /(RealMatrix matrix, double divisor) => Divide(matrix, divisor);

    /// <summary>Computes the eigenvalues and eigenvectors of a symmetric matrix.</summary>
    /// <remarks>
    /// The method reads only the diagonal and the elements below it, and takes the elements above it to be the same.
    /// A matrix with an element that is not finite has eigenvalues and eigenvectors of <see cref="double.NaN"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The matrix is not square.</exception>
    public SymmetricEigendecomposition DecomposeSymmetric()
    {
        if (Rows != Columns)
            throw new InvalidOperationException($"Only a square matrix can be symmetric, but this one has {Rows} rows and {Columns} columns.");
        if (Rows == 0)
            return new([], this);

        var largest = 0.0;
        for (var row = 0; row < Rows; row++)
        {
            foreach (var element in GetRow(row)[..(row + 1)])
                largest = Math.Max(largest, Math.Abs(element));
        }

        if (!double.IsFinite(largest))
            return new(Enumerable.Repeat(double.NaN, Rows).ToValueArray(), new(Rows, Columns, [.. Enumerable.Repeat(double.NaN, elements.Length)]));

        // Squares of large elements would overflow. A power of two brings them near one without rounding.
        var exponent = largest > 0 ? Math.ILogB(largest) : 0;
        var scaled = Matrix<double>.Build.Dense(Rows, Columns, (row, column) => Math.ScaleB(this[Math.Max(row, column), Math.Min(row, column)], -exponent));
        var decomposition = scaled.Evd(Symmetricity.Symmetric);
        return new(
            decomposition.EigenValues.Select(value => Math.ScaleB(value.Real, exponent)).ToValueArray(),
            FromOwnedArray(Rows, Columns, decomposition.EigenVectors.ToRowMajorArray()));
    }

    public bool Equals(RealMatrix? other)
    {
        if (other is null)
            return false;

        return ReferenceEquals(this, other)
            || (Rows == other.Rows && Columns == other.Columns && elements.AsSpan().SequenceEqual(other.elements.AsSpan()));
    }

    public override bool Equals(object? obj) => obj is RealMatrix other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Rows);
        hash.Add(Columns);
        foreach (var element in elements)
            hash.Add(element);
        return hash.ToHashCode();
    }

    public override string ToString() => $"[{string.Join(", ", Enumerable.Range(0, Rows).Select(row => $"[{string.Join(", ", GetRow(row).ToArray())}]"))}]";

    public static bool operator ==(RealMatrix? a, RealMatrix? b) => Equals(a, b);

    public static bool operator !=(RealMatrix? a, RealMatrix? b) => !Equals(a, b);

    private static void EnsureSameShape(RealMatrix a, RealMatrix b)
    {
        if (a.Rows != b.Rows || a.Columns != b.Columns)
            throw new ArgumentException($"A matrix of {a.Rows} rows and {a.Columns} columns cannot be combined element by element with one of {b.Rows} rows and {b.Columns} columns.", nameof(b));
    }

    // Enumerates the elements row by row without boxing them, whatever the lower bounds of the array.
    private static ImmutableArray<double> Copy(double[,] elements)
    {
        // The upper bound of an empty dimension is one below its lower bound. From int.MinValue it wraps around to
        // int.MaxValue, so enumerating such an array would read elements it does not have.
        if (elements.Length == 0)
            return ImmutableArray<double>.Empty;

        var copy = new double[elements.Length];
        var index = 0;
        foreach (var element in elements)
            copy[index++] = element;
        return ImmutableCollectionsMarshal.AsImmutableArray(copy);
    }
}

/// <summary>The eigenvalues of a symmetric matrix in ascending order, and the eigenvectors that belong to them.</summary>
/// <param name="Eigenvalues">The eigenvalues, smallest first. An eigenvalue that occurs several times is repeated.</param>
/// <param name="Eigenvectors">
/// An orthogonal matrix. Its column <c>i</c> is the eigenvector of eigenvalue <c>i</c> and has length one. The sign of
/// each column is arbitrary, and so is the choice of columns among equal eigenvalues.
/// </param>
public sealed record SymmetricEigendecomposition(ValueArray<double> Eigenvalues, RealMatrix Eigenvectors);
