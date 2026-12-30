using HEAL.HeuristicLib.Configuration;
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
        var interiorPositions = Math.Max(parent1.Count - 1, 0);
        var cutCount = Math.Clamp(numberOfPoints, 0, interiorPositions);
        var available = Enumerable.Range(1, interiorPositions).ToList();
        var cuts = new bool[parent1.Count];
        for (var i = 0; i < cutCount; i++)
        {
            var selected = random.NextInt(available.Count);
            cuts[available[selected]] = true;
            available.RemoveAt(selected);
        }

        var result = new bool[parent1.Count];
        var takeFirst = true;
        for (var i = 0; i < result.Length; i++)
        {
            if (cuts[i])
                takeFirst = !takeFirst;
            result[i] = takeFirst ? parent1[i] : parent2[i];
        }
        return BoolVector.FromOwnedArray(result);
    }
}
