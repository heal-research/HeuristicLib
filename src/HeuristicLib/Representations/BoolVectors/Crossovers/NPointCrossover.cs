using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>
/// Alternates between equally sized parents at distinct sampled cut positions in [1, length), so a child starts with
/// the first element of Parent1. <see cref="NumberOfPoints"/> is a count clamped to length - 1: zero or less copies
/// Parent1 without drawing, and a count of at least length - 1 switches parents at every position after the first. Empty
/// parents give an empty child without drawing.
/// </summary>
/// <remarks>
/// Described as generalized crossover by De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive
/// Systems, PhD thesis, University of Michigan, and as n-point crossover by Eiben and Smith (2003), Introduction to
/// Evolutionary Computing, Springer. One point is the crossover of Holland (1975), Adaptation in Natural and Artificial
/// Systems, University of Michigan Press.
/// </remarks>
[Configuration("BoolVector.NPointCrossover")]
public record NPointCrossover : SingleCandidateCrossover<BoolVector>, IOperatorContract<BoolVector>
{
    /// <summary>The number of cuts. The expected value is from one to one less than the vector length.</summary>
    /// <remarks>Zero or less copies the first parent, and a larger value cuts at every position.</remarks>
    public int NumberOfPoints { get; init; } = 2;

    public static Parameter<NPointCrossover, int> NumberOfPointsParameter { get; } =
        new(nameof(NumberOfPoints), static configuration => configuration.NumberOfPoints, static (configuration, value) => configuration with { NumberOfPoints = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [NumberOfPointsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant switch
    {
        BoolVectorLength => true,
        BoolVectorCardinality => false,
        _ => null
    };

    public override BoolVector CrossParents(Parents<BoolVector> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random, NumberOfPoints);

    public static BoolVector Cross(BoolVector parent1, BoolVector parent2, IRandomNumberGenerator random, int numberOfPoints = 2)
    {
        var length = parent1.Count;
        var interiorPositions = Math.Max(length - 1, 0);
        var cutCount = Math.Clamp(numberOfPoints, 0, interiorPositions);
        if (cutCount == 0)
            return parent1;

        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var result = new bool[length];
        var dst = result.AsSpan();

        if (cutCount == 1)
        {
            var cut = 1 + random.NextInt(interiorPositions);
            p1[..cut].CopyTo(dst);
            p2[cut..length].CopyTo(dst[cut..]);
            return BoolVector.FromOwnedArray(result);
        }

        if (cutCount == 2)
        {
            var s1 = random.NextInt(interiorPositions);
            var s2 = random.NextInt(interiorPositions - 1);
            var c1 = 1 + s1;
            var c2 = 1 + (s2 >= s1 ? s2 + 1 : s2);
            if (c1 > c2)
                (c1, c2) = (c2, c1);

            p1[..c1].CopyTo(dst);
            p2[c1..c2].CopyTo(dst[c1..c2]);
            p1[c2..].CopyTo(dst[c2..]);
            return BoolVector.FromOwnedArray(result);
        }

        var fitsOnStack = ((interiorPositions + 1) * sizeof(int)) + length <= StackAllocation.MaximumBytes;
        var rentedBit = fitsOnStack ? null : ArrayPool<int>.Shared.Rent(interiorPositions + 1);
        var rentedCuts = fitsOnStack ? null : ArrayPool<bool>.Shared.Rent(length);
        try
        {
            Span<int> bitBuffer = rentedBit is not null
                ? rentedBit.AsSpan(0, interiorPositions + 1)
                : stackalloc int[interiorPositions + 1];
            Span<bool> cuts = rentedCuts is not null ? rentedCuts.AsSpan(0, length) : stackalloc bool[length];
            cuts.Clear();

            var tree = new FenwickTree(bitBuffer, interiorPositions);
            var remaining = interiorPositions;
            for (var i = 0; i < cutCount; i++)
                cuts[tree.SelectAndRemove(random.NextInt(remaining--)) + 1] = true;

            var takeFirst = true;
            for (var i = 0; i < length; i++)
            {
                if (cuts[i])
                    takeFirst = !takeFirst;
                result[i] = takeFirst ? p1[i] : p2[i];
            }

            return BoolVector.FromOwnedArray(result);
        }
        finally
        {
            if (rentedBit is not null)
                ArrayPool<int>.Shared.Return(rentedBit);
            if (rentedCuts is not null)
                ArrayPool<bool>.Shared.Return(rentedCuts);
        }
    }
}
