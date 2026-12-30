using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.Representations;

public abstract class Vector
{
    public abstract int Count { get; }

    public static bool AreBroadcastable(Vector a, Vector b) => a.Count == b.Count || a.Count == 1 || b.Count == 1;

    public static bool AreBroadcastable(Vector vector, params ReadOnlySpan<Vector> others) =>
        TryGetBroadcastLength(vector, others, out _);

    public static bool AreBroadcastableTo(int length, params ReadOnlySpan<Vector> vectors)
    {
        if (length < 0)
            return false;

        foreach (var vector in vectors)
        {
            if (vector.Count != 1 && vector.Count != length)
                return false;
        }

        return true;
    }

    public static int BroadcastLength(Vector a, Vector b)
    {
        if (!AreBroadcastable(a, b))
            throw new ArgumentException("Vectors must be broadcastable.");

        return a.Count == 1 ? b.Count : a.Count;
    }

    public static int BroadcastLength(Vector vector, params ReadOnlySpan<Vector> others)
    {
        return TryGetBroadcastLength(vector, others, out var length)
            ? length
            : throw new ArgumentException("Vectors must be broadcastable.");
    }

    public static bool TryGetBroadcastLength(Vector vector, ReadOnlySpan<Vector> others, out int length)
    {
        length = vector.Count;
        foreach (var other in others)
        {
            if (other.Count == 1)
                continue;
            if (length == 1)
                length = other.Count;
            else if (other.Count != length)
            {
                length = 0;
                return false;
            }
        }

        return true;
    }
}

public abstract class Vector<T> : Vector, IReadOnlyList<T>
{
    protected ImmutableArray<T> Elements { get; }

    protected Vector(params ImmutableArray<T> elements)
    {
        Elements = elements.IsDefault ? [] : elements;
    }

    protected Vector(IEnumerable<T> elements)
        : this(elements.ToImmutableArray())
    {
    }

    protected static ImmutableArray<T> TakeOwnership(T[] elements) =>
        ImmutableCollectionsMarshal.AsImmutableArray(elements);

    public sealed override int Count => Elements.Length;

    public T this[int index] => Elements[index];

    public T this[Index index] => Elements[index];

    internal ReadOnlySpan<T> AsSpan() => Elements.AsSpan();

    internal T[] ToArray() => Elements.ToArray();

    /// <summary>
    /// The element at a coordinate, where a vector of length 1 supplies its only element for every coordinate.
    /// </summary>
    /// <remarks>
    /// Lengths are not checked, and a vector of length 1 does not check the coordinate either. Use
    /// <see cref="Vector.AreBroadcastableTo"/> once before reading the coordinates.
    /// </remarks>
    // Selecting the element is measurably faster in tight loops than selecting its index.
    public T BroadcastAt(int dimension) => Elements.Length == 1 ? Elements[0] : Elements[dimension];

    public bool Contains(T value) => Elements.Contains(value);

    public bool All(Predicate<T> predicate)
    {
#pragma warning disable S3267 // LINQ takes another delegate type, so each call would allocate one
        foreach (var element in Elements)
        {
            if (!predicate(element))
                return false;
        }
#pragma warning restore S3267

        return true;
    }

    public ReadOnlySpan<T>.Enumerator GetEnumerator() => Elements.AsSpan().GetEnumerator();

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)Elements).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((System.Collections.IEnumerable)Elements).GetEnumerator();

    protected bool HasSameElements(Vector<T> other) => Elements.AsSpan().SequenceEqual(other.Elements.AsSpan());

    protected int GetElementsHashCode()
    {
        var hash = new HashCode();
        foreach (var element in Elements)
        {
            hash.Add(element);
        }

        return hash.ToHashCode();
    }

    public override string ToString() => $"[{string.Join(", ", Elements)}]";
}
