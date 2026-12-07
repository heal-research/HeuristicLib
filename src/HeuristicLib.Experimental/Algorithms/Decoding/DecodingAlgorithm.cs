using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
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
/// The decoded candidates are evaluated by <see cref="Evaluator"/>, which belongs to the problem: caching, evaluation
/// limits and analyzers over the problem's candidates attach to it as they would to an algorithm that searches the
/// problem's candidates directly.
/// </para>
/// <para>
/// Best-so-far analysis without a named evaluator selects the evaluators of one candidate type. When the genotypes and
/// the problem's candidates are of one type, such as real vectors scaled by the decoder, it also selects the wrapped
/// algorithm's evaluator, which reports genotypes. Name <see cref="Evaluator"/> as the evaluator to observe then.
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
    /// <summary>Evaluates the decoded candidates on the problem.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

    public static Parameter<DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState>, IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>> DecoderParameter { get; } =
        new(nameof(Decoder), static algorithm => algorithm.Decoder, static (algorithm, value) => algorithm with { Decoder = value });

    public static Parameter<DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState>, IAlgorithm<TGenotype, TSearchState>> AlgorithmParameter { get; } =
        new(nameof(Algorithm), static algorithm => algorithm.Algorithm, static (algorithm, value) => algorithm with { Algorithm = value })
        {
            ChildExecution = static _ => ExecutionSignature.For<TGenotypeSearchSpace, DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>, TSearchState>(),
            ChildSearchSpace = static (algorithm, searchSpace) => searchSpace is TSearchSpace problemSearchSpace ? TypedSearchSpace.Of(algorithm.Decoder.SearchSpace(problemSearchSpace)) : null
        };

    public static Parameter<DecodingAlgorithm<TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [DecoderParameter, AlgorithmParameter, EvaluatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor(ResolutionScope<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState> scope)
    {
        var problem = new DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>(scope.Problem, Decoder, scope.Resolve(Evaluator));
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
