using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Runs an algorithm over genotypes on a problem over the candidates they decode to: the algorithm and all its operators
/// see the genotypes, and the problem sees only the decoded candidates.
/// </summary>
/// <remarks>
/// The wrapped algorithm binds to a <see cref="DecodedProblem{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace}"/>
/// over the search space that <see cref="Decoder"/> derives from the problem's. Its search states are this algorithm's
/// search states, so results hold genotypes, such as a self-adaptive candidate with its step sizes.
/// <para>
/// Validation checks the wrapped algorithm's operators against the genotype search space.
/// </para>
/// <para>
/// The wrapped algorithm's evaluator evaluates genotypes, so caching and analyzers attached to it see genotypes. To
/// evaluate the decoded candidates with an evaluator of the problem's candidates instead, such as a caching evaluator
/// keyed by the decoded candidate, put a
/// <see cref="DecodingEvaluator{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace}"/> in that slot.
/// </para>
/// <para>
/// Each executor of this algorithm binds the wrapped algorithm to a decoded problem of its own. Sharing an operator of the
/// wrapped algorithm around this algorithm, such as its caching evaluator across the turns of a cycle, therefore has no
/// effect. Share a caching evaluator inside such a decoding evaluator instead, which binds to the problem itself.
/// </para>
/// </remarks>
public sealed record DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState>(
    IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> Decoder,
    IAlgorithm<TGenotype, TSearchState> Algorithm)
    : Algorithm<DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState>, TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchState : class, ISearchState
{
    public static Parameter<DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState>, IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>> DecoderParameter { get; } =
        new(nameof(Decoder), static algorithm => algorithm.Decoder, static (algorithm, value) => algorithm with { Decoder = value });

    public static Parameter<DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState>, IAlgorithm<TGenotype, TSearchState>> AlgorithmParameter { get; } =
        new(nameof(Algorithm), static algorithm => algorithm.Algorithm, static (algorithm, value) => algorithm with { Algorithm = value })
        {
            ChildExecution = static _ => ExecutionSignature.For<TGenotypeSearchSpace, DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>, TSearchState>(),
            ChildSearchSpace = static (algorithm, searchSpace) => searchSpace is TSearchSpace problemSearchSpace ? TypedSearchSpace.Of(algorithm.Decoder.SearchSpace(problemSearchSpace)) : null
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [DecoderParameter, AlgorithmParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor(ResolutionScope<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState> scope)
    {
        var problem = new DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>(scope.Problem, Decoder);
        return scope.For<TGenotype, TGenotypeSearchSpace, DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>, TSearchState>(problem).Resolve(Algorithm);
    }
}

public static class DecodingAlgorithmExtensions
{
    extension<TGenotype, TSearchState>(IAlgorithm<TGenotype, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>
        /// Runs this algorithm over genotypes on problems over the candidates <paramref name="decoder"/> decodes them to.
        /// </summary>
        public DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState> Decoded<TCandidate, TSearchSpace, TGenotypeSearchSpace>(
            IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> decoder)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        {
            return new(decoder, algorithm);
        }
    }
}
