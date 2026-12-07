using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Maps the genotypes an algorithm searches to the candidates of a problem, so the algorithm can search another
/// representation than the problem's.
/// </summary>
/// <remarks>
/// Random keys represent permutations by real vectors (Bean, 1994), and a self-adaptive candidate decodes to its object
/// parameters (Beyer and Schwefel, 2002). The genotype search space derives from the problem's, so one decoder serves
/// every problem over <typeparamref name="TSearchSpace"/>.
/// <para>
/// Implement it as a stateless record, a value strategy like
/// <see cref="ICandidateComponent{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>.
/// </para>
/// </remarks>
public interface IDecoder<TGenotype, out TGenotypeSearchSpace, TCandidate, in TSearchSpace>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>Returns the search space of the genotypes for a problem over <paramref name="searchSpace"/>.</summary>
    TGenotypeSearchSpace SearchSpace(TSearchSpace searchSpace);

    /// <summary>Returns the candidate of <paramref name="searchSpace"/> that <paramref name="genotype"/> represents.</summary>
    TCandidate Decode(TGenotype genotype, TSearchSpace searchSpace);
}
