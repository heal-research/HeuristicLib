using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Draws each element uniformly within the search space bounds.</summary>
[Configuration("IntegerVector.UniformDistributedCreator")]
public record UniformDistributedCreator : SingleCandidateCreator<IntegerVector, IntegerVectorSearchSpace>
{
    public override IntegerVector CreateCandidate(IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        random.NextIntegerVectorUniform(searchSpace);

    public static IntegerVector Create(IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        random.NextIntegerVectorUniform(searchSpace);

    public static IntegerVector Create(IRandomNumberGenerator random, int length, IntegerVector minimum, IntegerVector maximum)
    {
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(length, minimum, maximum);
        return random.NextIntegerVectorUniform(minimum, maximum, length);
    }

    public static IntegerVector Create(IRandomNumberGenerator random, int length, int minimum, int maximum) =>
        Create(random, length, [minimum], [maximum]);
}
