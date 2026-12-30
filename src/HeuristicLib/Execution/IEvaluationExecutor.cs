using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.Execution;

public interface IEvaluationExecutor<TCandidate> : IOperatorExecutor
{
    IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random);

    /// <summary>
    /// Returns the objective vector of every neighbor without building them, or null when they have to be built and
    /// passed to <see cref="Evaluate"/>.
    /// </summary>
    /// <remarks>
    /// There is no default, because an evaluator that wraps another one and answers null gives right results but makes the
    /// search build and evaluate every neighbor, often hundreds of times the work. Three answers are right:
    /// <list type="bullet">
    /// <item><description>
    /// An evaluator that returns the qualities of another one unchanged passes the call on.
    /// </description></item>
    /// <item><description>
    /// An evaluator that changes qualities passes the call on with the quality that the other one gave the current
    /// solution, and changes the scores as it changes evaluated qualities.
    /// </description></item>
    /// <item><description>
    /// Every other evaluator returns null, which is always safe: one that evaluates by itself, one that evaluates something
    /// else than the neighbor, and one whose result for the same candidate differs between calls.
    /// </description></item>
    /// </list>
    /// <see cref="Operators.StatelessEvaluator{TCandidate}"/> and <see cref="Operators.SingleCandidateEvaluator{TCandidate}"/>
    /// return null for their authors, because they cannot wrap another evaluator.
    /// <para>
    /// A limit returns the scores of the first neighbors only, as far as its evaluations reach without the last one, which it
    /// keeps for the full evaluation of the neighbor the search moves to. The list is empty when nothing else is left.
    /// </para>
    /// <para>
    /// For an empty batch, null means that its neighbors would have no scores.
    /// </para>
    /// </remarks>
    /// <param name="neighbors">The neighbors to score.</param>
    /// <param name="quality">The objective vector that this evaluator gave the candidate the neighbors belong to.</param>
    /// <param name="random">The random number generator for this call.</param>
    IReadOnlyList<ObjectiveVector>? TryScore(Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random);

    /// <summary>
    /// Evaluates like <see cref="Evaluate"/>, but returns fewer objective vectors than candidates when a limit is used up:
    /// those of the first candidates, up to the first one without an evaluation.
    /// </summary>
    /// <remarks>
    /// <see cref="Evaluate"/> answers with a fallback instead, which looks like any other quality. A search over neighbors
    /// calls this method, so a limit gives it no fallback. Only a cache around the limit can still hold one from an earlier
    /// call of <see cref="Evaluate"/>.
    /// <para>
    /// There is no default, because a forgotten one would hide a limit, and a search could move to a fallback after all. An
    /// evaluator that wraps another one calls the same method of that one. An evaluator that wraps none returns
    /// <see cref="Evaluate"/>, as <see cref="Operators.StatelessEvaluator{TCandidate}"/> and
    /// <see cref="Operators.SingleCandidateEvaluator{TCandidate}"/> do for their authors.
    /// </para>
    /// </remarks>
    IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random);
}

public static class EvaluationOperationResolutionExtensions
{
    extension(ResolutionScope scope)
    {
        public IEvaluationExecutor<TCandidate> Resolve<TCandidate, TSearchSpace, TProblem>(IOperator<Evaluation, TCandidate> source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).Resolve(source);

        [return: NotNullIfNotNull(nameof(source))]
        public IEvaluationExecutor<TCandidate>? ResolveOptional<TCandidate, TSearchSpace, TProblem>(IOperator<Evaluation, TCandidate>? source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).ResolveOptional(source);

        public bool TryResolve<TCandidate, TSearchSpace, TProblem>(IOperator<Evaluation, TCandidate> source, TProblem problem,
            [NotNullWhen(true)] out IEvaluationExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).TryResolve(source, out executor, out reason);
    }

    extension<TCandidate, TSearchSpace, TProblem>(ResolutionScope<TCandidate, TSearchSpace, TProblem> scope)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        public IEvaluationExecutor<TCandidate> Resolve(IOperator<Evaluation, TCandidate> source) =>
            (IEvaluationExecutor<TCandidate>)scope.ResolveOperator<Evaluation, TCandidate, TSearchSpace, TProblem>(source);

        [return: NotNullIfNotNull(nameof(source))]
        public IEvaluationExecutor<TCandidate>? ResolveOptional(IOperator<Evaluation, TCandidate>? source) => source is null ? null : scope.Resolve(source);

        public bool TryResolve(IOperator<Evaluation, TCandidate> source,
            [NotNullWhen(true)] out IEvaluationExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason) =>
            scope.TryResolveOperator(source, out executor, out reason);
    }
}
