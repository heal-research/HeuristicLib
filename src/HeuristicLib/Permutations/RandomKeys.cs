using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>Random keys: a real vector in <c>[0, 1]ⁿ</c> represents the permutation that sorts it.</summary>
/// <remarks>
/// Equal keys keep the order of their positions. Lets real-vector algorithms search permutation problems (Bean, 1994, Genetic Algorithms and Random Keys for
/// Sequencing and Optimization, ORSA Journal on Computing 6(2)). Many key vectors represent one permutation, so caching
/// the decoded candidates saves evaluations.
/// </remarks>
public sealed record RandomKeys : IDecoder<RealVector, BoundedRealVectorSearchSpace, Permutation, PermutationSearchSpace>
{
    public static RandomKeys Instance { get; } = new();

    public BoundedRealVectorSearchSpace DeriveSearchSpace(PermutationSearchSpace searchSpace)
    {
        return new BoundedRealVectorSearchSpace(searchSpace.Length, 0, 1);
    }

    public Permutation Decode(RealVector genotype, PermutationSearchSpace searchSpace)
    {
        return [.. Enumerable.Range(0, genotype.Count).OrderBy(position => genotype[position])];
    }
}
