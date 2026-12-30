using System.Numerics.Tensors;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// An immutable array with any number of dimensions. The elements are stored in one block in row-major order, so the last
/// index changes fastest. Two arrays are equal when they have the same shape and elements.
/// </summary>
/// <remarks>
/// Reshaping an array or selecting along its first axis copies no elements. A small selection therefore keeps the whole
/// block alive. Copy it to avoid this, as in <c>new NDArray&lt;double&gt;(selection.Shape, selection.AsSpan())</c>.
/// </remarks>
public sealed class NDArray<T> : IEquatable<NDArray<T>>
    where T : notnull
{
    private readonly ImmutableArray<T> elements;
    private readonly int offset;

    /// <summary>Creates a vector from a copy of <paramref name="values"/>.</summary>
    public NDArray(ReadOnlySpan<T> values)
        : this([values.Length], values)
    {
    }

    /// <summary>Creates an array from a copy of <paramref name="values"/> in row-major order.</summary>
    /// <exception cref="ArgumentException">The shape has another number of elements.</exception>
    public NDArray(ArrayShape shape, ReadOnlySpan<T> values)
    {
        ThrowIfElementCountDiffers(shape, values.Length);

        Shape = shape;
        Length = values.Length;
        elements = ImmutableArray.Create(values);
    }

    internal NDArray(ArrayShape shape, ImmutableArray<T> elements, int offset, int length)
    {
        Shape = shape;
        Length = length;
        this.elements = elements;
        this.offset = offset;
    }

    public ArrayShape Shape { get; }

    /// <summary>The number of dimensions.</summary>
    public int Rank => Shape.Rank;

    /// <summary>The number of elements, not the size of the first dimension.</summary>
    public int Length { get; }

    private int FirstDimension => Rank > 0
        ? Shape[0]
        : throw new InvalidOperationException("A scalar array has no first axis to select from.");

    /// <summary>Returns the element at the given position, which has one index for each dimension.</summary>
    /// <exception cref="ArgumentException">The number of indices is not the number of dimensions.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An index is outside its dimension.</exception>
    public T this[params ReadOnlySpan<int> indices]
    {
        get
        {
            ThrowIfIndexCountDiffers(indices.Length);

            var dimensions = Shape.AsSpan();
            var position = 0;
            for (var axis = 0; axis < dimensions.Length; axis++)
                position = (position * dimensions[axis]) + CheckIndex(axis, indices[axis], dimensions[axis]);
            return elements[offset + position];
        }
    }

    /// <inheritdoc cref="this[ReadOnlySpan{int}]"/>
    public T this[params ReadOnlySpan<Index> indices]
    {
        get
        {
            ThrowIfIndexCountDiffers(indices.Length);

            var dimensions = Shape.AsSpan();
            var position = 0;
            for (var axis = 0; axis < dimensions.Length; axis++)
            {
                var dimension = dimensions[axis];
                position = (position * dimension) + CheckIndex(axis, indices[axis].GetOffset(dimension), dimension);
            }

            return elements[offset + position];
        }
    }

    /// <summary>
    /// Selects a range along the first axis, like <c>a[1:3]</c> in NumPy. The result has the same number of dimensions and
    /// shares the elements.
    /// </summary>
    /// <exception cref="InvalidOperationException">The array is a scalar.</exception>
    public NDArray<T> this[Range range]
    {
        get
        {
            var (start, count) = range.GetOffsetAndLength(FirstDimension);
            return Slice(start, count);
        }
    }

    /// <summary>
    /// Selects <paramref name="count"/> entries along the first axis. The result has the same number of dimensions and
    /// shares the elements.
    /// </summary>
    /// <exception cref="InvalidOperationException">The array is a scalar.</exception>
    public NDArray<T> Slice(int start, int count)
    {
        if ((uint)start > (uint)FirstDimension)
            throw new ArgumentOutOfRangeException(nameof(start));
        if ((uint)count > (uint)(FirstDimension - start))
            throw new ArgumentOutOfRangeException(nameof(count));

        var otherDimensions = Shape[1..];
        var subarrayLength = otherDimensions.ElementCount;
        return new([count, .. otherDimensions.AsSpan()], elements, offset + (start * subarrayLength), count * subarrayLength);
    }

    /// <summary>
    /// Returns the part of the array at an index of the first axis, like <c>a[1]</c> in NumPy. For a matrix, this is one row
    /// as a vector. The result has one dimension less and shares the elements.
    /// </summary>
    /// <exception cref="InvalidOperationException">The array is a scalar.</exception>
    public NDArray<T> GetSubarray(Index index)
    {
        var position = CheckIndex(0, index.GetOffset(FirstDimension), FirstDimension);
        var otherDimensions = Shape[1..];
        var subarrayLength = otherDimensions.ElementCount;
        return new(otherDimensions, elements, offset + (position * subarrayLength), subarrayLength);
    }

    /// <summary>Returns the same elements in the same order with other dimensions, without copying them.</summary>
    /// <exception cref="ArgumentException">The shape has another number of elements.</exception>
    public NDArray<T> Reshape(ArrayShape shape)
    {
        ThrowIfElementCountDiffers(shape, Length);
        return new(shape, elements, offset, Length);
    }

    /// <summary>Returns the element of a scalar array.</summary>
    /// <exception cref="InvalidOperationException">The array has a dimension, also if it has only one element.</exception>
    public T GetScalar()
    {
        if (Rank != 0)
            throw new InvalidOperationException($"An array of shape {Shape} is not a scalar.");
        return elements[offset];
    }

    /// <summary>Returns all elements in row-major order without copying them.</summary>
    public ReadOnlySpan<T> AsSpan() => elements.AsSpan(offset, Length);

    internal ReadOnlyMemory<T> AsMemory() => elements.AsMemory().Slice(offset, Length);

    /// <summary>Returns a view of the array that can also select along other axes than the first one.</summary>
    /// <remarks>
    /// A selection such as <c>array.AsTensorSpan()[.., 1..2]</c> lives only as long as a span. Use
    /// <see cref="NDArray.CopyFrom{T}"/> to keep it.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The array is a scalar, for which tensor spans have no shape.</exception>
    public ReadOnlyTensorSpan<T> AsTensorSpan()
    {
        if (Rank == 0)
            throw new InvalidOperationException($"A tensor span cannot represent a scalar. Use {nameof(GetScalar)} instead.");
        return NDArray.CreateTensorSpan(AsSpan(), Shape);
    }

    private int CheckIndex(int axis, int index, int dimension)
    {
        if ((uint)index >= (uint)dimension)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The index is outside axis {axis} of an array of shape {Shape}.");
        return index;
    }

    private void ThrowIfIndexCountDiffers(int count)
    {
        if (count != Rank)
            throw new ArgumentException($"An array of shape {Shape} needs {Rank} indices, but {count} were given.");
    }

    internal static void ThrowIfElementCountDiffers(ArrayShape shape, int count)
    {
        if (shape.ElementCount != count)
            throw new ArgumentException($"An array of shape {shape} has {shape.ElementCount} elements, not {count}.", nameof(shape));
    }

    public bool Equals(NDArray<T>? other)
    {
        if (other is null)
            return false;

        return ReferenceEquals(this, other)
            || (Shape == other.Shape && AsSpan().SequenceEqual(other.AsSpan(), EqualityComparer<T>.Default));
    }

    public override bool Equals(object? obj) => obj is NDArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(typeof(T));
        hash.Add(Shape);
        foreach (var element in AsSpan())
            hash.Add(element);
        return hash.ToHashCode();
    }

    /// <summary>Returns the elements with one pair of brackets per dimension, such as <c>[[1, 2], [3, 4]]</c>.</summary>
    public override string ToString()
    {
        // The text consists of items inside nested brackets. An item is an element or, at a dimension of zero, "[]".
        var depth = 0;
        var itemCount = 1;
        while (depth < Rank && Shape[depth] != 0)
            itemCount *= Shape[depth++];

        // Not recursive, because the number of dimensions has no limit.
        var text = new StringBuilder().Append('[', depth);
        for (var item = 0; item < itemCount; item++)
        {
            if (item > 0)
            {
                var completed = CountCompletedDimensions(item, depth);
                text.Append(']', completed).Append(", ").Append('[', completed);
            }

            text.Append(depth == Rank ? $"{AsSpan()[item]}" : "[]");
        }

        return text.Append(']', depth).ToString();
    }

    /// <summary>Counts the dimensions, from the last of <paramref name="depth"/> backwards, that end before <paramref name="item"/>.</summary>
    private int CountCompletedDimensions(int item, int depth)
    {
        var axis = depth - 1;
        while (item % Shape[axis] == 0)
            item /= Shape[axis--];
        return depth - 1 - axis;
    }

    public static bool operator ==(NDArray<T>? left, NDArray<T>? right) => Equals(left, right);

    public static bool operator !=(NDArray<T>? left, NDArray<T>? right) => !Equals(left, right);
}

/// <summary>Creates arrays whose element type follows from the values.</summary>
public static class NDArray
{
    /// <summary>Creates an array without dimensions that holds one element.</summary>
    public static NDArray<T> Scalar<T>(T value)
        where T : notnull
    {
        return new([], [value]);
    }

    /// <summary>
    /// Creates an array backed by <paramref name="values"/> in row-major order, without copying them.
    /// The caller transfers ownership of the array and must not mutate it after this method returns.
    /// </summary>
    /// <exception cref="ArgumentException">The shape has another number of elements.</exception>
    public static NDArray<T> FromOwnedArray<T>(ArrayShape shape, T[] values)
        where T : notnull
    {
        NDArray<T>.ThrowIfElementCountDiffers(shape, values.Length);
        return new(shape, ImmutableCollectionsMarshal.AsImmutableArray(values), 0, values.Length);
    }

    /// <summary>Creates a matrix from a copy of <paramref name="rows"/>.</summary>
    /// <exception cref="ArgumentException">
    /// The rows differ in length, or there are none. Without rows, their length is unknown, so pass the shape to the
    /// constructor of <see cref="NDArray{T}"/> instead.
    /// </exception>
    public static NDArray<T> FromRows<T>(IReadOnlyList<T[]> rows)
        where T : notnull
    {
        if (rows.Count == 0)
            throw new ArgumentException("Without a row, the length of the rows is unknown. Use a shape instead.", nameof(rows));

        var length = rows[0].Length;
        for (var row = 1; row < rows.Count; row++)
        {
            if (rows[row].Length != length)
                throw new ArgumentException($"Row {row} has {rows[row].Length} elements, but the first row has {length}.", nameof(rows));
        }

        ArrayShape shape = [rows.Count, length];
        var elements = new T[shape.ElementCount];
        for (var row = 0; row < rows.Count; row++)
            rows[row].CopyTo(elements, row * length);

        return FromOwnedArray(shape, elements);
    }

    /// <summary>Creates a matrix from a copy of <paramref name="values"/>.</summary>
    public static NDArray<T> FromArray<T>(T[,] values)
        where T : notnull
    {
        return FromOwnedArray([values.GetLength(0), values.GetLength(1)], CopyElements<T>(values));
    }

    /// <summary>Creates an array with three dimensions from a copy of <paramref name="values"/>.</summary>
    public static NDArray<T> FromArray<T>(T[,,] values)
        where T : notnull
    {
        return FromOwnedArray([values.GetLength(0), values.GetLength(1), values.GetLength(2)], CopyElements<T>(values));
    }

    /// <summary>Creates an array from a copy of the elements that a tensor span shows.</summary>
    /// <exception cref="ArgumentException">The tensor span has no dimensions.</exception>
    public static NDArray<T> CopyFrom<T>(ReadOnlyTensorSpan<T> values)
        where T : notnull
    {
        // Only the default tensor span has no dimensions. It has no element either, so it is not a scalar.
        if (values.Rank == 0)
            throw new ArgumentException("The tensor span has no dimensions.", nameof(values));

        var dimensions = new int[values.Rank];
        for (var axis = 0; axis < dimensions.Length; axis++)
            dimensions[axis] = checked((int)values.Lengths[axis]);

        var shape = ArrayShape.Create(dimensions);
        var elements = new T[shape.ElementCount];
        values.FlattenTo(elements);
        return FromOwnedArray(shape, elements);
    }

    /// <summary>Views the elements in row-major order as an array of the given shape, which must not be a scalar.</summary>
    internal static ReadOnlyTensorSpan<T> CreateTensorSpan<T>(ReadOnlySpan<T> values, ArrayShape shape)
    {
        var rank = shape.Rank;
        Span<nint> lengths = StackAllocation.Fits<nint>(rank) ? stackalloc nint[rank] : new nint[rank];
        for (var axis = 0; axis < rank; axis++)
            lengths[axis] = shape[axis];
        return new(values, lengths);
    }

    // The elements of an array of any rank lie in row-major order, whatever its lower bounds.
    private static T[] CopyElements<T>(Array values)
    {
        ref var first = ref Unsafe.As<byte, T>(ref MemoryMarshal.GetArrayDataReference(values));
        return MemoryMarshal.CreateReadOnlySpan(ref first, values.Length).ToArray();
    }
}
