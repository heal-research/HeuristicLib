namespace HEAL.HeuristicLib.Decoding;

/// <summary>
/// Maps the genotypes an algorithm searches to the candidates of a problem, so the algorithm can search another
/// representation than the problem's.
/// </summary>
/// <remarks>
/// Use it with <c>problem.DecodedBy(decoder)</c>, which gives a problem over the genotypes, or with
/// <c>algorithm.Decoded(decoder)</c>, which gives an algorithm for the problem.
/// <para>
/// The genotype search space derives from the problem's, so one decoder serves every <typeparamref name="TProblem"/>.
/// </para>
/// <para>
/// Implement it as an immutable record that holds only its own settings. Read problem data, such as the durations of a
/// schedule, from the problem. A decoder that needs none implements
/// <see cref="IDecoder{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace}"/> instead.
/// </para>
/// </remarks>
public interface IDecoder<TGenotype, out TGenotypeSearchSpace, TCandidate, in TSearchSpace, in TProblem>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    /// <summary>Returns the search space of the genotypes for a problem over <paramref name="searchSpace"/>.</summary>
    /// <remarks>It has no problem to read, because validation derives the genotype search space from the search space alone.</remarks>
    TGenotypeSearchSpace DeriveSearchSpace(TSearchSpace searchSpace);

    /// <summary>Returns the candidate of <paramref name="problem"/> that <paramref name="genotype"/> represents.</summary>
    TCandidate Decode(TGenotype genotype, TProblem problem);
}

/// <summary>A decoder that needs no problem data, so it serves every problem over <typeparamref name="TSearchSpace"/>.</summary>
public interface IDecoder<TGenotype, out TGenotypeSearchSpace, TCandidate, in TSearchSpace>
    : IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>Returns the candidate of <paramref name="searchSpace"/> that <paramref name="genotype"/> represents.</summary>
    TCandidate Decode(TGenotype genotype, TSearchSpace searchSpace);

    TCandidate IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>>.Decode(TGenotype genotype, IProblem<TCandidate, TSearchSpace> problem)
    {
        return Decode(genotype, problem.SearchSpace);
    }
}
