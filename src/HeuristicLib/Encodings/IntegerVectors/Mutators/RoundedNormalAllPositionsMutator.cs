using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.IntegerVectors;

public record RoundedNormalAllPositionsMutator
    : SingleCandidateMutator<IntegerVector, IntegerVectorSearchSpace>
{
    /// <summary>
    /// Standard deviations per dimension. A scalar is broadcast to every dimension.
    /// </summary>
    public RealVector Sigma { get; init; } = new(1.0);

    public static Parameter<RoundedNormalAllPositionsMutator, RealVector> SigmaParameter { get; } =
        new(nameof(Sigma), static mutator => mutator.Sigma, static (mutator, value) => mutator with { Sigma = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [SigmaParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override IntegerVector MutateCandidate(IntegerVector parent, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace, Sigma);

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace, RealVector sigma)
    {
        return Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, sigma);
    }

    public static IntegerVector Mutate(IntegerVector candidate, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum, RealVector sigma)
    {
        if (!Vector.AreBroadcastableTo(candidate.Count, minimum, maximum, sigma))
            throw new ArgumentException("Minimum, maximum, and sigma must each have length 1 or match the candidate length.");

        IntegerVectorOperatorValidation.Bounds(candidate.Count, minimum, maximum);

        var length = candidate.Count;
        if (length == 0)
            return candidate;

        var result = candidate.ToArray();
        for (var i = 0; i < length; i++)
        {
            var s = sigma.Count == 1 ? sigma[0] : sigma[i];
            var value = random.NextNormal(candidate[i], s);
            result[i] = RealVector.RoundToIntegerAt(value, minimum, maximum, i);
        }

        return IntegerVector.FromOwnedArray(result);
    }
}
