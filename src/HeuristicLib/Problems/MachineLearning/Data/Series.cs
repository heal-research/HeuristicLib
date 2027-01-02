using System.Numerics.Tensors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.MachineLearning;

/// <summary>A named column of a <see cref="DataFrame"/> whose element type is known only at run time.</summary>
/// <remarks>
/// Name the element type to read the column, as in <c>series.GetValues&lt;int&gt;()</c>. Without a type,
/// <see cref="SeriesExtensions"/> reads <see cref="double"/>. Every series is a <see cref="Series{T}"/> or a
/// <see cref="CategoricalSeries"/>. There are no other kinds.
/// </remarks>
public abstract class Series
{
    private protected Series(string name, int count, DType dType, ArrayShape valueShape)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Series name must not be empty.", nameof(name));

        Name = name;
        Count = count;
        DType = dType;
        ValueShape = valueShape;
    }

    public string Name { get; }

    /// <summary>The number of rows, whatever the number of elements in each.</summary>
    public int Count { get; }

    /// <summary>The type of a single element, also when each row holds several.</summary>
    public DType DType { get; }

    /// <summary>The shape of the value in one row, such as <c>[]</c> for a number and <c>[64]</c> for a vector of 64 numbers.</summary>
    public ArrayShape ValueShape { get; }

    /// <summary>Whether each row holds one element. A vector of length one is not scalar.</summary>
    public bool IsScalar => ValueShape.Rank == 0;

    /// <summary>The column without its values.</summary>
    public ColumnSchema Schema => CreateSchema();

    /// <inheritdoc cref="Series{T}.GetValues()"/>
    public ReadOnlyMemory<T> GetValues<T>()
        where T : notnull
    {
        return As<T>().GetValues();
    }

    /// <inheritdoc cref="Series{T}.GetValue(int)"/>
    public T GetValue<T>(int row)
        where T : notnull
    {
        return As<T>().GetValue(row);
    }

    /// <inheritdoc cref="Series{T}.GetArray()"/>
    public ReadOnlyTensorSpan<T> GetArray<T>()
        where T : notnull
    {
        return As<T>().GetArray();
    }

    /// <inheritdoc cref="Series{T}.GetArray(int)"/>
    public ReadOnlyTensorSpan<T> GetArray<T>(int row)
        where T : notnull
    {
        return As<T>().GetArray(row);
    }

    /// <summary>Creates a column with one row of the matrix, copied as a vector, in each row.</summary>
    public static Series<T> FromArray<T>(string name, T[,] values)
        where T : notnull
    {
        return new(name, NDArray.FromArray(values));
    }

    /// <summary>Creates a column with a matrix in each row, copied from <paramref name="values"/> along its first dimension.</summary>
    public static Series<T> FromArray<T>(string name, T[,,] values)
        where T : notnull
    {
        return new(name, NDArray.FromArray(values));
    }

    /// <summary>Creates a column with a vector in each row, copied from <paramref name="rows"/>.</summary>
    /// <exception cref="ArgumentException">The vectors differ in length, or there are none.</exception>
    public static Series<T> FromRows<T>(string name, IReadOnlyList<T[]> rows)
        where T : notnull
    {
        return new(name, NDArray.FromRows(rows));
    }

    /// <summary>Returns a column with a copy of the given rows, in their order.</summary>
    /// <param name="rows">The positions of the rows, counted from <paramref name="firstRow"/>.</param>
    /// <param name="firstRow">The row that counts as the first one.</param>
    internal abstract Series SelectRows(ReadOnlySpan<int> rows, int firstRow = 0);

    private protected virtual ColumnSchema CreateSchema() => new(Name, DType, ValueShape);

    internal Series<T> As<T>()
        where T : notnull
    {
        return this as Series<T> ?? throw new InvalidOperationException(DType == DType.Category
            ? $"Series '{Name}' has categories, not elements of type {NameOf<T>()}. Read it as a {nameof(CategoricalSeries)}."
            : $"Series '{Name}' has elements of type {DType}, not {NameOf<T>()}.");
    }

    private protected int CheckRow(int row)
    {
        if ((uint)row >= (uint)Count)
            throw new ArgumentOutOfRangeException(nameof(row), row, $"Series '{Name}' has {Count} rows.");
        return row;
    }

    // The requested type need not be an element type.
    private static string NameOf<T>() => DType.IsSupported<T>() ? $"{DType.Of<T>()}" : typeof(T).Name;
}

/// <summary>A named column that holds one element, a vector or an array with more dimensions in each row, all of the same shape.</summary>
/// <typeparam name="T">One of the C# types that <see cref="Numerics.DType"/> lists. Creating a series of any other type fails.</typeparam>
public sealed class Series<T> : Series
    where T : notnull
{
    /// <summary>Creates a column with one element in each row from a copy of <paramref name="values"/>.</summary>
    public Series(string name, IEnumerable<T> values)
        : this(name, CreateVector(values.ToArray()))
    {
    }

    /// <summary>Creates a column whose rows are the entries of <paramref name="data"/> along its first axis.</summary>
    /// <exception cref="ArgumentException"><paramref name="data"/> is a scalar array, which has no axis for the rows.</exception>
    public Series(string name, NDArray<T> data)
        : base(name, CountRows(name, data), DType.Of<T>(), data.Shape[1..])
    {
        Data = data;
    }

    /// <summary>All elements of the column. The first axis counts the rows.</summary>
    public NDArray<T> Data { get; }

    /// <summary>
    /// Creates a series backed by <paramref name="values"/> without copying it.
    /// The caller must not modify the array after transferring ownership.
    /// </summary>
    public static Series<T> FromOwnedArray(string name, T[] values) => new(name, CreateVector(values));

    /// <summary>Returns the elements of a scalar column, one for each row, without copying them.</summary>
    /// <exception cref="InvalidOperationException">The rows hold vectors or other arrays, also if these have one element.</exception>
    public ReadOnlyMemory<T> GetValues()
    {
        if (!IsScalar)
            throw CreateNotScalarException();
        return Data.AsMemory();
    }

    /// <summary>Returns the element in one row of a scalar column.</summary>
    /// <exception cref="InvalidOperationException">The rows hold vectors or other arrays, also if these have one element.</exception>
    public T GetValue(int row)
    {
        if (!IsScalar)
            throw CreateNotScalarException();
        return Data.AsSpan()[CheckRow(row)];
    }

    /// <summary>Returns a view of the whole column. Its first axis counts the rows.</summary>
    public ReadOnlyTensorSpan<T> GetArray() => Data.AsTensorSpan();

    /// <summary>Returns a view of the vector or array in one row.</summary>
    /// <exception cref="InvalidOperationException">The column is scalar. Use <see cref="GetValue(int)"/> instead.</exception>
    public ReadOnlyTensorSpan<T> GetArray(int row)
    {
        if (IsScalar)
            throw new InvalidOperationException($"Series '{Name}' has one value per row, not an array. Use {nameof(GetValue)} instead.");

        var length = ValueShape.ElementCount;
        return NDArray.CreateTensorSpan(Data.AsSpan().Slice(CheckRow(row) * length, length), ValueShape);
    }

    internal override Series SelectRows(ReadOnlySpan<int> rows, int firstRow = 0)
    {
        ArrayShape shape = [rows.Length, .. ValueShape.AsSpan()];
        var length = ValueShape.ElementCount;
        var elements = new T[shape.ElementCount];
        var source = Data.AsSpan()[(firstRow * length)..];
        if (length == 1)
        {
            for (var i = 0; i < rows.Length; i++)
                elements[i] = source[rows[i]];
        }
        else
        {
            for (var i = 0; i < rows.Length; i++)
                source.Slice(rows[i] * length, length).CopyTo(elements.AsSpan(i * length));
        }

        return new Series<T>(Name, NDArray.FromOwnedArray(shape, elements));
    }

    private InvalidOperationException CreateNotScalarException()
    {
        return new($"Series '{Name}' has an array of shape {ValueShape} in each row, not one value. Use {nameof(GetArray)} instead.");
    }

    private static int CountRows(string name, NDArray<T> data)
    {
        if (data.Rank == 0)
            throw new ArgumentException($"Series '{name}' needs an array with an axis for the rows.", nameof(data));
        return data.Shape[0];
    }

    private static NDArray<T> CreateVector(T[] values) => NDArray.FromOwnedArray([values.Length], values);
}

/// <summary>Reads a column of unknown element type as <see cref="double"/>. Any other element type must be named.</summary>
public static class SeriesExtensions
{
    extension(Series series)
    {
        /// <inheritdoc cref="Series{T}.GetValues()"/>
        public ReadOnlyMemory<double> GetValues() => series.GetValues<double>();

        /// <inheritdoc cref="Series{T}.GetValue(int)"/>
        public double GetValue(int row) => series.GetValue<double>(row);

        /// <inheritdoc cref="Series{T}.GetArray()"/>
        public ReadOnlyTensorSpan<double> GetArray() => series.GetArray<double>();

        /// <inheritdoc cref="Series{T}.GetArray(int)"/>
        public ReadOnlyTensorSpan<double> GetArray(int row) => series.GetArray<double>(row);
    }
}
