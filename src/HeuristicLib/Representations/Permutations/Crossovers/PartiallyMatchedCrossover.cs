using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Copies an inclusive segment from Parent1 by swapping mapped values in Parent2. For lengths at least four, the segment leaves at least two positions outside it. All such segments are equally likely, and drawing one needs no rejection.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as partially mapped crossover (PMX) by Goldberg and Lingle (1985), Alleles, Loci, and the Traveling
/// Salesman Problem, Proceedings of the First International Conference on Genetic Algorithms and Their Applications.
/// </remarks>
[Configuration("Permutation.PartiallyMatchedCrossover")]
public record PartiallyMatchedCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count != parent2.Count)
            throw new ArgumentException("Both parents must have the same length.", nameof(parent2));
        if (parent1.Count < 2)
            return parent1;

        var p1 = parent1.AsSpan();
        var length = p1.Length;
        var (start, end) = DrawSegment(length, random);
        var result = parent2.ToArray();

        // The position of each value in result, kept current while values are exchanged.
        var rentedPositions = StackAllocation.Fits<int>(length) ? null : ArrayPool<int>.Shared.Rent(length);
        try
        {
            Span<int> positions = rentedPositions is not null ? rentedPositions.AsSpan(0, length) : stackalloc int[length];
            for (var i = 0; i < length; i++)
                positions[result[i]] = i;

            for (var i = start; i <= end; i++)
            {
                var p1Val = p1[i];
                var displaced = result[i];
                var source = positions[p1Val];
                result[i] = p1Val;
                result[source] = displaced;
                positions[displaced] = source;
                positions[p1Val] = i;
            }

            return Permutation.FromRearrangedArray(result);
        }
        finally
        {
            if (rentedPositions is not null)
                ArrayPool<int>.Shared.Return(rentedPositions);
        }
    }

    /// <summary>
    /// Draws the first and last position of a segment of at least two positions, uniformly over all segments that leave
    /// two positions outside, or over all segments when the length is below four.
    /// </summary>
    internal static (int Start, int End) DrawSegment(int length, IRandomNumberGenerator random)
    {
        if (length < 4)
            return random.NextSegment(length);

        // A segment length and its complement have length + 2 start positions together, whichever length is drawn. Sharing
        // the second draw between the two gives every segment the same probability.
        var segmentLength = random.NextInt(2, length - 1);
        var start = random.NextInt(length + 2);
        var startCount = length - segmentLength + 1;
        if (start >= startCount)
        {
            start -= startCount;
            segmentLength = length - segmentLength;
        }

        return (start, start + segmentLength - 1);
    }
}
