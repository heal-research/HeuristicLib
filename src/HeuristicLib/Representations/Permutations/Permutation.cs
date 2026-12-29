using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.Permutations;

[CollectionBuilder(typeof(Permutation), nameof(Create))]
public sealed class Permutation : Vector<int>, IEquatable<Permutation>
{
    public Permutation(params ImmutableArray<int> elements)
        : base(elements)
    {
        ValidatePermutation();
    }

    public Permutation(IEnumerable<int> elements)
        : base(elements)
    {
        ValidatePermutation();
    }

    private Permutation(ImmutableArray<int> elements, bool validate)
        : base(elements)
    {
        if (validate)
            ValidatePermutation();
    }

    // The priority makes Create([a, b]) choose this overload, which would otherwise tie with the ImmutableArray one.
    [OverloadResolutionPriority(1)]
    public static Permutation Create(params ReadOnlySpan<int> elements) => FromOwnedArray(elements.ToArray());

    /// <summary>Creates a permutation backed by <paramref name="elements"/> without copying it.</summary>
    public static Permutation Create(ImmutableArray<int> elements) => new(elements);

    public static Permutation Create(IEnumerable<int> elements) => new(elements);

    /// <summary>
    /// Creates a permutation backed by <paramref name="elements"/> without copying it.
    /// The caller transfers ownership of the array and must not mutate it after this method returns.
    /// </summary>
    public static Permutation FromOwnedArray(int[] elements) => new(TakeOwnership(elements));

    // Wraps elements this type or trusted internal operators rearranged from a valid permutation,
    // which form a valid permutation by construction.
    internal static Permutation FromRearrangedArray(int[] elements) => new(TakeOwnership(elements), validate: false);

    private void ValidatePermutation()
    {
        if (!IsValidPermutation(Elements.AsSpan()))
            throw new ArgumentException("The provided elements do not form a valid permutation.");
    }

    private static bool IsValidPermutation(ReadOnlySpan<int> values)
    {
        Span<bool> seen = StackAllocation.Fits<bool>(values.Length)
            ? stackalloc bool[values.Length]
            : new bool[values.Length];
        seen.Clear();

        foreach (var value in values)
        {
            if (value < 0 || value >= values.Length || seen[value])
            {
                return false;
            }

            seen[value] = true;
        }

        return true;
    }

    public static Permutation CreateRandom(int length, IRandomNumberGenerator rng) =>
        rng.NextPermutation(length);

    public static Permutation Range(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var elements = new int[count];
        for (var i = 0; i < elements.Length; i++)
            elements[i] = i;

        return FromRearrangedArray(elements);
    }

    public Permutation Swap(int index1, int index2)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index1, Count);
        ArgumentOutOfRangeException.ThrowIfNegative(index2);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index2, Count);

        if (index1 == index2)
        {
            return this;
        }

        var newElements = Elements.ToArray();
        (newElements[index1], newElements[index2]) = (newElements[index2], newElements[index1]);
        return FromRearrangedArray(newElements);
    }

    /// <summary>Reverses the inclusive segment from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public Permutation Reverse(int start, int end)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(start, Count);
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(end, Count);

        if (start == end)
        {
            return this;
        }

        var newElements = Elements.ToArray();
        Array.Reverse(newElements, start, end - start + 1);
        return FromRearrangedArray(newElements);
    }

    /// <summary>
    /// Moves the inclusive segment from <paramref name="start"/> to <paramref name="end"/> so that it begins at
    /// <paramref name="destination"/>, keeping the order of the remaining elements.
    /// </summary>
    /// <param name="start">The segment's first position, in <c>[0, Count)</c>.</param>
    /// <param name="end">The segment's last position, in <c>[start, Count)</c>.</param>
    /// <param name="destination">
    /// The segment's first position in the result, in <c>[0, Count - (end - start + 1)]</c>.
    /// </param>
    public Permutation Translocate(int start, int end, int destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(start, Count);
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(end, Count);
        var segmentLength = end - start + 1;
        ArgumentOutOfRangeException.ThrowIfNegative(destination);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(destination, Count - segmentLength);

        if (destination == start)
        {
            return this;
        }

        var source = Elements.AsSpan();
        var result = new int[Count];
        var dest = result.AsSpan();
        if (destination < start)
        {
            source[..destination].CopyTo(dest);
            source.Slice(start, segmentLength).CopyTo(dest.Slice(destination, segmentLength));
            source[destination..start].CopyTo(dest.Slice(destination + segmentLength));
            source[(end + 1)..].CopyTo(dest.Slice(end + 1));
        }
        else
        {
            source[..start].CopyTo(dest);
            var shiftedLength = destination - start;
            source.Slice(end + 1, shiftedLength).CopyTo(dest.Slice(start, shiftedLength));
            source.Slice(start, segmentLength).CopyTo(dest.Slice(destination, segmentLength));
            source[(destination + segmentLength)..].CopyTo(dest.Slice(destination + segmentLength));
        }

        return FromRearrangedArray(result);
    }

    /// <summary>The permutation that maps each element to its position in this one.</summary>
    public Permutation Inverse()
    {
        var inverse = new int[Count];
        for (var i = 0; i < inverse.Length; i++)
            inverse[this[i]] = i;
        return FromRearrangedArray(inverse);
    }

    public bool Equals(Permutation? other) =>
        other is not null && (ReferenceEquals(this, other) || HasSameElements(other));

    public override bool Equals(object? obj) => obj is Permutation other && Equals(other);

    public override int GetHashCode() => GetElementsHashCode();

    public static bool operator ==(Permutation? a, Permutation? b) => Equals(a, b);
    public static bool operator !=(Permutation? a, Permutation? b) => !Equals(a, b);
}
