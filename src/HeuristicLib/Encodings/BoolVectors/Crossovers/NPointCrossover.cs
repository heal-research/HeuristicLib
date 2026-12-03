using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.BoolVectors;

/// <summary>
/// Alternates between equally sized parents at distinct sampled positions in [0, length).
/// A cut at zero switches to Parent2 before copying any elements. NumberOfPoints must be positive and no greater
/// than the parent length, so empty parents are rejected.
/// </summary>
/// <remarks>
/// Described as generalized crossover by De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive
/// Systems, PhD thesis, University of Michigan, and as n-point crossover by Eiben and Smith (2003), Introduction to
/// Evolutionary Computing, Springer. One point is the crossover of Holland (1975), Adaptation in Natural and Artificial
/// Systems, University of Michigan Press.
/// </remarks>
public record NPointCrossover : SingleCandidateCrossover<BoolVector>, IOperatorContract<BoolVector>
{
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

    protected override ICrossoverExecutor<BoolVector> CreateExecutor<TRunSearchState>(
        ResolutionScope<BoolVector, ISearchSpace<BoolVector>, IProblem<BoolVector, ISearchSpace<BoolVector>>, TRunSearchState> scope)
    {
        if (NumberOfPoints <= 0)
            throw new InvalidOperationException("NumberOfPoints must be positive.");
        return base.CreateExecutor(scope);
    }

    public override BoolVector CrossParents(Parents<BoolVector> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random, NumberOfPoints);

    public static BoolVector Cross(BoolVector parent1, BoolVector parent2, IRandomNumberGenerator random, int numberOfPoints = 2)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(numberOfPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(numberOfPoints, parent1.Count);

        var available = Enumerable.Range(0, parent1.Count).ToList();
        var cuts = new bool[parent1.Count];
        for (var i = 0; i < numberOfPoints; i++)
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
