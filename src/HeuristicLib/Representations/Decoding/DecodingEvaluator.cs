using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Decoding;

/// <summary>
/// Evaluates genotypes by decoding them and evaluating the decoded candidates with <see cref="Evaluator"/>, an evaluator of
/// the problem's candidates.
/// </summary>
/// <remarks>
/// Put it in the evaluator slot of an algorithm that runs on a
/// <see cref="DecodedProblem{TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem}"/>, created by
/// <c>problem.DecodedBy(decoder)</c> or by <c>algorithm.Decoded(decoder)</c>. It decodes with the decoder of that problem. A
/// <see cref="CachingEvaluator{TCandidate, TKey}"/> in <see cref="Evaluator"/> then caches by decoded candidate, so
/// genotypes that decode to one candidate are evaluated once, and analyzers of the problem's candidates observe
/// <see cref="Evaluator"/>.
/// <para>
/// <see cref="Evaluator"/> binds to the problem behind the decoded one. Validation does not check it against that problem's
/// search space, because the genotype search space does not determine it.
/// </para>
/// </remarks>
public sealed record DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>(IOperator<Evaluation, TCandidate> Evaluator)
    : Evaluator<TGenotype, TGenotypeSearchSpace, IDecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TProblem>>
    where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public static Parameter<DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static evaluator => evaluator.Evaluator, static (evaluator, value) => evaluator with { Evaluator = value })
        {
            ChildExecution = static execution => new ExecutionSignature(typeof(TSearchSpace), typeof(TProblem), execution.SearchState)
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [EvaluatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IEvaluationExecutor<TGenotype> CreateExecutor<TSearchState>(ResolutionScope<TGenotype, TGenotypeSearchSpace, IDecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TProblem>, TSearchState> scope)
    {
        var evaluator = scope.For<TCandidate, TSearchSpace, TProblem, TSearchState>(scope.Problem.Problem).Resolve(Evaluator);
        return new Executor(scope.Problem, evaluator, scope.CancellationToken);
    }

    private sealed class Executor(IDecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TProblem> problem, IEvaluationExecutor<TCandidate> evaluator, CancellationToken cancellationToken)
        : EvaluationExecutor<TGenotype>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TGenotype> candidates, IRandomNumberGenerator random)
        {
            return evaluator.Evaluate(problem.Decode(candidates, cancellationToken), random);
        }

        // The other evaluator scores neighbors of a decoded candidate, and these are neighbors of its genotype.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TGenotype> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TGenotype> candidates, IRandomNumberGenerator random)
        {
            return evaluator.EvaluateWithinLimit(problem.Decode(candidates, cancellationToken), random);
        }
    }
}

public static class DecodingEvaluator
{
    /// <summary>
    /// Returns an evaluator for an algorithm that runs on <paramref name="problem"/>: it decodes the genotypes and evaluates
    /// the decoded candidates with <paramref name="evaluator"/>, which may need the concrete problem behind it.
    /// </summary>
    /// <param name="problem">Supplies the type arguments only and is not kept.</param>
    /// <param name="evaluator">Evaluates the decoded candidates.</param>
    public static DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> For<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>(
        DecodedProblem<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> problem,
        IOperator<Evaluation, TCandidate> evaluator)
        where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        return new(evaluator);
    }

    /// <summary>
    /// Returns an evaluator for an algorithm that runs on any problem <paramref name="decoder"/> serves: it decodes the
    /// genotypes and evaluates the decoded candidates with <paramref name="evaluator"/>.
    /// </summary>
    /// <param name="decoder">
    /// Supplies the type arguments only and is not kept. The evaluator decodes with the decoder of the problem it runs on.
    /// </param>
    /// <param name="evaluator">Evaluates the decoded candidates.</param>
    public static DecodingEvaluator<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> For<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem>(
        IDecoder<TGenotype, TGenotypeSearchSpace, TCandidate, TSearchSpace, TProblem> decoder,
        IOperator<Evaluation, TCandidate> evaluator)
        where TGenotypeSearchSpace : class, ISearchSpace<TGenotype>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        return new(evaluator);
    }
}
