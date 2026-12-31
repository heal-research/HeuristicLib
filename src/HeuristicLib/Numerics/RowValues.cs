using System.Numerics.Tensors;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>Calculates many rows at once with a method of the user.</summary>
/// <param name="values">The values in the order of the parameters of the method.</param>
internal delegate void RowCalculation(ReadOnlySpan<RowValues> values);

/// <summary>The elements of one value in several rows, which lie one after the other in row-major order.</summary>
/// <param name="elements">The array that contains them, with elements of the type of the value.</param>
/// <param name="start">The first element of the first row.</param>
/// <param name="rowCount">The number of rows.</param>
/// <param name="shape">The shape of the value in one row.</param>
internal readonly struct RowValues(Array elements, int start, int rowCount, ArrayShape shape)
{
    internal Array Elements { get; } = elements;

    internal int Start { get; } = start;

    /// <summary>The number of elements in all rows.</summary>
    internal int ElementCount => rowCount * shape.ElementCount;

    /// <summary>Selects rows of a column without copying them.</summary>
    internal static RowValues FromColumn<T>(ReadOnlyMemory<T> column, int firstRow, int rowCount, ArrayShape shape)
    {
        if (!MemoryMarshal.TryGetArray(column, out var segment))
            throw new ArgumentException("The column must be stored in an array.", nameof(column));

        return new RowValues(segment.Array!, segment.Offset + (firstRow * shape.ElementCount), rowCount, shape);
    }

    internal Span<T> AsSpan<T>() => ((T[])Elements).AsSpan(Start, ElementCount);

    internal ReadOnlySpan<T> AsReadOnlySpan<T>() => AsSpan<T>();

    /// <summary>Views the elements as an array whose first dimension counts the rows.</summary>
    internal TensorSpan<T> AsTensorSpan<T>()
    {
        var rank = shape.Rank + 1;
        Span<nint> lengths = StackAllocation.Fits<nint>(rank) ? stackalloc nint[rank] : new nint[rank];
        lengths[0] = rowCount;
        for (var axis = 1; axis < rank; axis++)
            lengths[axis] = shape[axis - 1];
        return new(AsSpan<T>(), lengths);
    }

    internal ReadOnlyTensorSpan<T> AsReadOnlyTensorSpan<T>() => AsTensorSpan<T>();
}
