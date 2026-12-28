using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Decoding;

/// <summary>
/// A problem over genotypes: it decodes them and evaluates the candidates they represent on <see cref="Problem"/>, so the
/// problem sees nothing of the genotypes.
/// </summary>
/// <remarks>
/// Create it with <c>problem.DecodedBy(decoder)</c>. Its search space is the one the decoder derives from the problem's.
/// Results hold genotypes, which <see cref="Decode(TGenotype)"/> turns into candidates of <see cref="Problem"/>.
/// <para>
/// A decoded problem can itself be decoded, such as real vectors with step sizes that decode to random keys, which decode
/// to a permutation.
/// </para>
/// </remarks>
public sealed class DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>
    : Problem<DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>, TGenotype, TGenotypeSearchSpace>,
        IDecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TProblem>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public DecodedProblem(TProblem problem, IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> decoder)
        : base(problem.Objective, decoder.DeriveSearchSpace(problem.SearchSpace))
    {
        Problem = problem;
        Decoder = decoder;
    }

    public TProblem Problem { get; }

    public IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> Decoder { get; }

    /// <summary>Returns the candidate of <see cref="Problem"/> that <paramref name="genotype"/> represents.</summary>
    public TCandidate Decode(TGenotype genotype)
    {
        return Decoder.Decode(genotype, Problem);
    }

    // Decoding can be the expensive part, so a canceled run starts no further one.
    public IReadOnlyList<TCandidate> Decode(IReadOnlyList<TGenotype> genotypes, CancellationToken cancellationToken)
    {
        return [.. genotypes.Select(genotype =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Decode(genotype);
        })];
    }

    public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TGenotype> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return Problem.Evaluate(Decode(candidates, cancellationToken), random, cancellationToken);
    }
}

/// <summary>What an operator over genotypes needs from the decoded problem it runs on: the decoding and the problem behind it.</summary>
/// <remarks>
/// <see cref="DecodedProblem{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem}"/> implements it. An
/// operator that names this interface with a general problem type, as
/// <see cref="DecodingEvaluator{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem}"/> does, also runs on
/// the decoded problem of a more specific one.
/// </remarks>
public interface IDecodedProblem<TGenotype, out TGenotypeSearchSpace, TCandidate, out TProblem> : IProblem<TGenotype, TGenotypeSearchSpace>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TProblem : class
{
    /// <summary>The problem whose candidates the genotypes represent.</summary>
    TProblem Problem { get; }

    /// <summary>Returns the candidates of <see cref="Problem"/> that <paramref name="genotypes"/> represent, in their order.</summary>
    /// <param name="genotypes">The genotypes to decode.</param>
    /// <param name="cancellationToken">Checked before each genotype.</param>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled before the last genotype.</exception>
    IReadOnlyList<TCandidate> Decode(IReadOnlyList<TGenotype> genotypes, CancellationToken cancellationToken);
}

public static class DecodedProblemExtensions
{
    extension<TProblem, TCandidate, TSearchSpace>(Problem<TProblem, TCandidate, TSearchSpace> problem)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        /// <summary>
        /// Returns this problem as a problem over the genotypes that <paramref name="decoder"/> decodes to its candidates,
        /// for any algorithm that searches them.
        /// </summary>
        public DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> DecodedBy<TGenotype, TGenotypeSearchSpace>(
            IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> decoder)
            where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        {
            return new((TProblem)problem, decoder);
        }
    }

    extension<TCandidate, TSearchSpace>(IProblem<TCandidate, TSearchSpace> problem)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        /// <summary>
        /// Returns a problem whose concrete type is not known as a problem over the genotypes that <paramref name="decoder"/>
        /// decodes to its candidates, such as each of several problems of different types in one experiment.
        /// </summary>
        // A concrete problem fits both overloads, and the other one keeps its type.
        [OverloadResolutionPriority(-1)]
        public DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>> DecodedBy<TGenotype, TGenotypeSearchSpace>(
            IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>> decoder)
            where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        {
            return new(problem, decoder);
        }
    }
}
