using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Decoding;

/// <summary>
/// Runs an algorithm over genotypes on a problem over the candidates they decode to: the algorithm and all its operators
/// see the genotypes, and the problem sees only the decoded candidates.
/// </summary>
/// <remarks>
/// Use it where the algorithm must run on the problem itself, such as a preset that brings its own decoder or a parameter
/// grid that varies the decoder. Otherwise run the algorithm on <c>problem.DecodedBy(decoder)</c>, which gives the same
/// results.
/// <para>
/// The wrapped algorithm binds to a <see cref="DecodedProblem{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem}"/>
/// over the search space that <see cref="Decoder"/> derives from the problem's, and validation checks its operators against
/// that search space. Its search states are this algorithm's search states, so results hold genotypes.
/// </para>
/// <para>
/// The wrapped algorithm's evaluator evaluates genotypes, so caching and analyzers attached to it see genotypes. To
/// evaluate the decoded candidates with an evaluator of the problem's candidates instead, such as a caching evaluator
/// keyed by the decoded candidate, put a
/// <see cref="DecodingEvaluator{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem}"/> in that slot. Its
/// evaluator sees the problem as <typeparamref name="TProblem"/>, the type the decoder names, so one that needs a more
/// specific problem runs only on <c>problem.DecodedBy(decoder)</c>.
/// </para>
/// <para>
/// Each executor of this algorithm binds the wrapped algorithm to a decoded problem of its own. Sharing an operator of the
/// wrapped algorithm around this algorithm, such as its caching evaluator across the turns of a cycle, therefore has no
/// effect. Share a caching evaluator inside such a decoding evaluator instead, which binds to the problem itself, or run the
/// cycle on <c>problem.DecodedBy(decoder)</c>.
/// </para>
/// </remarks>
public sealed record DecodingAlgorithm<TCandidate, TSearchSpace, TProblem, TGenotype, TGenotypeSearchSpace, TSearchState>(
    IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> Decoder,
    IAlgorithm<TGenotype, TSearchState> Algorithm)
    : Algorithm<DecodingAlgorithm<TCandidate, TSearchSpace, TProblem, TGenotype, TGenotypeSearchSpace, TSearchState>, TCandidate, TSearchSpace, TProblem, TSearchState>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchState : class, ISearchState
{
    public static Parameter<DecodingAlgorithm<TCandidate, TSearchSpace, TProblem, TGenotype, TGenotypeSearchSpace, TSearchState>, IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>> DecoderParameter { get; } =
        new(nameof(Decoder), static algorithm => algorithm.Decoder, static (algorithm, value) => algorithm with { Decoder = value });

    public static Parameter<DecodingAlgorithm<TCandidate, TSearchSpace, TProblem, TGenotype, TGenotypeSearchSpace, TSearchState>, IAlgorithm<TGenotype, TSearchState>> AlgorithmParameter { get; } =
        new(nameof(Algorithm), static algorithm => algorithm.Algorithm, static (algorithm, value) => algorithm with { Algorithm = value })
        {
            ChildExecution = static _ => ExecutionSignature.For<TGenotypeSearchSpace, DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>, TSearchState>(),
            ChildSearchSpace = static (algorithm, searchSpace) => searchSpace is TSearchSpace problemSearchSpace ? TypedSearchSpace.Of(algorithm.Decoder.DeriveSearchSpace(problemSearchSpace)) : null
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [DecoderParameter, AlgorithmParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        var problem = new DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>(scope.Problem, Decoder);
        return scope.For<TGenotype, TGenotypeSearchSpace, DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>, TSearchState>(problem).Resolve(Algorithm);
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
        public DecodingAlgorithm<TCandidate, TSearchSpace, TProblem, TGenotype, TGenotypeSearchSpace, TSearchState> Decoded<TCandidate, TSearchSpace, TProblem, TGenotypeSearchSpace>(
            IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> decoder)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace>
            where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        {
            return new(decoder, algorithm);
        }
    }
}
