using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// A problem over genotypes: it decodes them and evaluates the candidates with an evaluator of <see cref="Problem"/>, so
/// the problem sees nothing of the genotypes.
/// </summary>
/// <remarks>
/// <see cref="DecodingAlgorithm{TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState}"/> creates it and
/// binds the algorithm it wraps to it. Its search space is the one the decoder derives from the problem's.
/// </remarks>
public sealed class DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> : IProblem<TGenotype, TGenotypeSearchSpace>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    private readonly IEvaluationExecutor<TCandidate> evaluator;

    internal DecodedProblem(IProblem<TCandidate, TSearchSpace> problem, IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> decoder, IEvaluationExecutor<TCandidate> evaluator)
    {
        Problem = problem;
        Decoder = decoder;
        SearchSpace = decoder.SearchSpace(problem.SearchSpace);
        this.evaluator = evaluator;
    }

    public IProblem<TCandidate, TSearchSpace> Problem { get; }

    public IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> Decoder { get; }

    public TGenotypeSearchSpace SearchSpace { get; }

    public ObjectiveDirections Objective => Problem.Objective;

    /// <summary>Returns the candidate of the problem that <paramref name="genotype"/> represents.</summary>
    public TCandidate Decode(TGenotype genotype)
    {
        return Decoder.Decode(genotype, Problem.SearchSpace);
    }

    public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TGenotype> candidates, IRandomNumberGenerator random)
    {
        return evaluator.Evaluate([.. candidates.Select(Decode)], random);
    }
}
