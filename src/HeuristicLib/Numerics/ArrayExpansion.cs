using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>Repeats the elements of an array along its missing dimensions and those of length 1, as NumPy does.</summary>
internal static class ArrayExpansion
{
    /// <summary>Fills <paramref name="target"/> with the repeated elements of <paramref name="source"/>.</summary>
    internal static void Expand<T>(ReadOnlySpan<T> source, ReadOnlySpan<int> sourceShape, Span<T> target, ReadOnlySpan<int> targetShape)
    {
        if (target.IsEmpty)
            return;

        if (source.Length == 1)
        {
            target.Fill(source[0]);
            return;
        }

        if (source.Length == target.Length)
        {
            source.CopyTo(target);
            return;
        }

        var parts = new Parts(source.Length, sourceShape, target.Length, targetShape);
        for (var i = 0; i < targetShape[0]; i++)
            Expand(source.Slice(i * parts.SourceStep, parts.SourceLength), parts.GetSourceShape(sourceShape), target.Slice(i * parts.TargetLength, parts.TargetLength), targetShape[1..]);
    }

    /// <summary>Adds every element of <paramref name="target"/> to the element of <paramref name="source"/> that <see cref="Expand{T}"/> repeats there.</summary>
    internal static void AddTo(Span<double> source, ReadOnlySpan<int> sourceShape, ReadOnlySpan<double> target, ReadOnlySpan<int> targetShape)
    {
        if (target.IsEmpty)
            return;

        if (source.Length == 1)
        {
            source[0] += TensorPrimitives.Sum(target);
            return;
        }

        if (source.Length == target.Length)
        {
            TensorPrimitives.Add(source, target, source);
            return;
        }

        var parts = new Parts(source.Length, sourceShape, target.Length, targetShape);
        for (var i = 0; i < targetShape[0]; i++)
            AddTo(source.Slice(i * parts.SourceStep, parts.SourceLength), parts.GetSourceShape(sourceShape), target.Slice(i * parts.TargetLength, parts.TargetLength), targetShape[1..]);
    }

    /// <summary>Divides both arrays along the first dimension of the target.</summary>
    private readonly struct Parts
    {
        private readonly bool hasFirstDimension;

        internal Parts(int sourceLength, ReadOnlySpan<int> sourceShape, int targetLength, ReadOnlySpan<int> targetShape)
        {
            // The missing first dimensions of the source count as dimensions of length 1.
            hasFirstDimension = sourceShape.Length == targetShape.Length;
            var isRepeated = !hasFirstDimension || sourceShape[0] != targetShape[0];
            SourceLength = isRepeated ? sourceLength : sourceLength / targetShape[0];
            SourceStep = isRepeated ? 0 : SourceLength;
            TargetLength = targetLength / targetShape[0];
        }

        internal int SourceLength { get; }

        internal int SourceStep { get; }

        internal int TargetLength { get; }

        internal ReadOnlySpan<int> GetSourceShape(ReadOnlySpan<int> sourceShape) => hasFirstDimension ? sourceShape[1..] : sourceShape;
    }
}
