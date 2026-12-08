using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Two decoders in sequence: the genotypes decode with <see cref="Inner"/> to the genotypes of <see cref="Outer"/>,
/// which decode to the problem's candidates.
/// </summary>
/// <remarks>
/// Running an algorithm through the composed decoder means the same as nesting two
/// <see cref="DecodingAlgorithm{TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState}"/> wrappers.
/// </remarks>
public sealed record ComposedDecoder<TGenotype, TGenotypeSearchSpace, TMiddle, TMiddleSearchSpace, TCandidate, TSearchSpace>(
    IDecoder<TGenotype, TGenotypeSearchSpace, TMiddle, TMiddleSearchSpace> Inner,
    IDecoder<TMiddle, TMiddleSearchSpace, TCandidate, TSearchSpace> Outer)
    : IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TMiddleSearchSpace : class, ISearchSpace<TMiddle>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public TGenotypeSearchSpace SearchSpace(TSearchSpace searchSpace)
    {
        return Inner.SearchSpace(Outer.SearchSpace(searchSpace));
    }

    public TCandidate Decode(TGenotype genotype, TSearchSpace searchSpace)
    {
        return Outer.Decode(Inner.Decode(genotype, Outer.SearchSpace(searchSpace)), searchSpace);
    }
}

public static class DecoderExtensions
{
    extension<TGenotype, TGenotypeSearchSpace, TMiddle, TMiddleSearchSpace>(IDecoder<TGenotype, TGenotypeSearchSpace, TMiddle, TMiddleSearchSpace> inner)
        where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        where TMiddleSearchSpace : class, ISearchSpace<TMiddle>
    {
        /// <summary>Decodes with this decoder and then with <paramref name="outer"/>.</summary>
        public ComposedDecoder<TGenotype, TGenotypeSearchSpace, TMiddle, TMiddleSearchSpace, TCandidate, TSearchSpace> Then<TCandidate, TSearchSpace>(
            IDecoder<TMiddle, TMiddleSearchSpace, TCandidate, TSearchSpace> outer)
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            return new(inner, outer);
        }
    }
}
