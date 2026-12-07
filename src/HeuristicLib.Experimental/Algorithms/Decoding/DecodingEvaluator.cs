using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Evaluates genotypes by decoding them with <see cref="Decoder"/> and evaluating the decoded candidates with
/// <see cref="Evaluator"/>, an evaluator of the problem's candidates.
/// </summary>
/// <remarks>
/// Put it in the evaluator slot of the algorithm that a
/// <see cref="DecodingAlgorithm{TCandidate, TSearchSpace, TGenotype, TGenotypeSearchSpace, TSearchState}"/> with the same
/// decoder wraps, to evaluate the problem's candidates rather than genotypes. A
/// <see cref="CachingEvaluator{TCandidate, TKey}"/> in <see cref="Evaluator"/> then caches by decoded candidate, so
/// genotypes that decode to one candidate, such as self-adaptive candidates that differ only in their step sizes, are
/// evaluated once, and analyzers of the problem's candidates observe <see cref="Evaluator"/>.
/// <para>
/// It binds to the <see cref="DecodedProblem{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace}"/> of that
/// decoding algorithm, whose decoder must equal <see cref="Decoder"/>, which is checked when the executor is built.
/// <see cref="Evaluator"/> binds to the problem the decoding algorithm runs on. Validation does not check
/// <see cref="Evaluator"/> against that problem's search space, because the genotype search space does not determine it.
/// </para>
/// </remarks>
public sealed record DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>(
    IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> Decoder,
    IOperator<Evaluation, TCandidate> Evaluator)
    : Evaluator<TGenotype, TGenotypeSearchSpace, DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public static Parameter<DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>, IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>> DecoderParameter { get; } =
        new(nameof(Decoder), static evaluator => evaluator.Decoder, static (evaluator, value) => evaluator with { Decoder = value });

    public static Parameter<DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static evaluator => evaluator.Evaluator, static (evaluator, value) => evaluator with { Evaluator = value })
        {
            ChildExecution = static execution => new ExecutionSignature(typeof(TSearchSpace), typeof(IProblem<TCandidate, TSearchSpace>), execution.SearchState),
            ChildSearchSpace = static (_, _) => null
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [DecoderParameter, EvaluatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <exception cref="InvalidOperationException">The decoding algorithm decodes with another decoder than <see cref="Decoder"/>.</exception>
    protected override IEvaluationExecutor<TGenotype> CreateExecutor<TSearchState>(ResolutionScope<TGenotype, TGenotypeSearchSpace, DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>, TSearchState> scope)
    {
        var problem = scope.Problem;
        if (!Equals(problem.Decoder, Decoder))
        {
            throw new InvalidOperationException($"The decoding evaluator's decoder {Decoder} differs from the decoder {problem.Decoder} of the decoding algorithm it runs in.");
        }

        var evaluator = scope.For<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState>(problem.Problem).Resolve(Evaluator);
        return new Executor(problem, evaluator);
    }

    private sealed class Executor(DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> problem, IEvaluationExecutor<TCandidate> evaluator)
        : EvaluationExecutor<TGenotype>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TGenotype> candidates, IRandomNumberGenerator random)
        {
            return evaluator.Evaluate([.. candidates.Select(problem.Decode)], random);
        }
    }
}

public static class DecodingEvaluator
{
    /// <summary>Returns an evaluator of <paramref name="decoder"/>'s genotypes that evaluates the decoded candidates with <paramref name="evaluator"/>.</summary>
    public static DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> Create<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace>(
        IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace> decoder,
        IOperator<Evaluation, TCandidate> evaluator)
        where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new(decoder, evaluator);
    }
}
