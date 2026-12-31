using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// The dimensions of an array, such as <c>[12, 8]</c> for a matrix with twelve rows and eight columns. Two shapes are equal
/// when they list the same dimensions.
/// </summary>
/// <remarks>
/// The default value is <c>[]</c>, the shape of a scalar, which has one element. It differs from <c>[1]</c>, a vector with
/// one element, and from <c>[0]</c>, a vector without elements.
/// </remarks>
[CollectionBuilder(typeof(ArrayShape), nameof(Create))]
public readonly record struct ArrayShape
{
    private readonly ValueArray<int> dimensions;

    private ArrayShape(ValueArray<int> dimensions)
    {
        this.dimensions = dimensions;
    }

    /// <summary>The number of dimensions, which is 0 for a scalar, 1 for a vector and 2 for a matrix.</summary>
    public int Rank => dimensions.Count;

    /// <summary>The product of all dimensions, which is 1 for a scalar.</summary>
    public int ElementCount
    {
        get
        {
            var count = 1;
            foreach (var dimension in AsSpan())
                count *= dimension;
            return count;
        }
    }

    public int this[int axis]
    {
        get
        {
            if ((uint)axis >= (uint)Rank)
                throw new ArgumentOutOfRangeException(nameof(axis), axis, $"The shape {this} has {Rank} dimensions.");
            return dimensions[axis];
        }
    }

    /// <summary>Selects a range of the dimensions. For the shape <c>[2, 3, 4]</c>, the range <c>1..</c> returns <c>[3, 4]</c>.</summary>
    public ArrayShape this[Range axes] => new(ValueArray.FromOwnedArray(AsSpan()[axes].ToArray()));

    /// <summary>Creates a shape, as the collection expression <c>[12, 8]</c> does.</summary>
    /// <remarks>
    /// Dimensions of zero do not count towards the limit on the number of elements, so <c>[0, 65536, 65536]</c> is rejected
    /// like <c>[1, 65536, 65536]</c>. Every part of a valid shape is therefore a valid shape.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is negative.</exception>
    /// <exception cref="ArgumentException">The number of elements exceeds <see cref="int.MaxValue"/>.</exception>
    public static ArrayShape Create(ReadOnlySpan<int> dimensions)
    {
        foreach (var dimension in dimensions)
        {
            if (dimension < 0)
                throw new ArgumentOutOfRangeException(nameof(dimensions), dimension, "A dimension must not be negative.");
        }

        if (!TryCreate(dimensions, out var shape))
            throw new ArgumentException($"An array cannot have more than {int.MaxValue} elements.", nameof(dimensions));

        return shape;
    }

    /// <summary>Creates a shape from dimensions that are not negative, unless it has too many elements.</summary>
    internal static bool TryCreate(ReadOnlySpan<int> dimensions, out ArrayShape shape)
    {
        shape = default;
        var elementCount = 1L;
        foreach (var dimension in dimensions)
        {
            elementCount *= Math.Max(dimension, 1);
            if (elementCount > int.MaxValue)
                return false;
        }

        shape = new(ValueArray.FromOwnedArray(dimensions.ToArray()));
        return true;
    }

    internal ReadOnlySpan<int> AsSpan() => dimensions.AsSpan();

    public ImmutableArray<int>.Enumerator GetEnumerator() => dimensions.GetEnumerator();

    public override string ToString() => dimensions.ToString();
}
