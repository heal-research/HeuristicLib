using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Identifies evaluating candidates when declaring an operator slot.</summary>
/// <remarks>
/// An evaluator can also score neighbors that are not built yet, see <see cref="IEvaluationExecutor{TCandidate}.TryScore"/>.
/// A wrapper sees that as a call of its own, whose result is null when the evaluator has no scores. A scored neighbor is
/// candidate work like an evaluated candidate, so counters and limits treat both alike. A choice of evaluators does not
/// score, whichever child it chooses, because the quality of the current solution may come from another one.
/// </remarks>
public sealed class Evaluation : IItemOperation<Evaluation>
{
    static bool IOperation<Evaluation>.IsExecutor<TCandidate, TSearchState>(IExecutor executor) =>
        executor is IEvaluationExecutor<TCandidate>;

    static IExecutor IOperation<Evaluation>.Wrap<TCandidate, TSearchState, TWrapper>(IExecutor executor, TWrapper wrapper) =>
        new WrappedExecutor<TCandidate, TWrapper>(executor, wrapper);

    static IExecutor IItemOperation<Evaluation>.Route<TCandidate, TSearchState>(WeightedRouter<IExecutor> children) =>
        new RoutedExecutor<TCandidate>(children);

    static bool IOperation<Evaluation>.SupportsCandidateWork => true;

    private readonly struct Invocation<TCandidate>(IEvaluationExecutor<TCandidate> executor,
        IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, bool isWithinLimit = false)
        : IInvocation<IReadOnlyList<ObjectiveVector>>
    {
        private readonly IEvaluationExecutor<TCandidate> executor = executor;
        private readonly IRandomNumberGenerator random = random;

        public IRandomNumberGenerator Random => random;

        public IReadOnlyList<ObjectiveVector> Proceed(IExecutor? executor = null, IRandomNumberGenerator? random = null)
        {
            return isWithinLimit
                ? ((IEvaluationExecutor<TCandidate>?)executor ?? this.executor).EvaluateWithinLimit(candidates, random ?? this.random)
                : ((IEvaluationExecutor<TCandidate>?)executor ?? this.executor).Evaluate(candidates, random ?? this.random);
        }

        public int CountCandidateWork(IReadOnlyList<ObjectiveVector> result) => isWithinLimit ? result.Count : candidates.Count;
    }

    private readonly struct ScoringInvocation<TCandidate>(IEvaluationExecutor<TCandidate> executor,
        Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        : IInvocation<IReadOnlyList<ObjectiveVector>?>
    {
        private readonly IEvaluationExecutor<TCandidate> executor = executor;
        private readonly IRandomNumberGenerator random = random;

        public IRandomNumberGenerator Random => random;

        // A wrapper that names an executor chooses among several, and the quality may come from any of them.
        public IReadOnlyList<ObjectiveVector>? Proceed(IExecutor? executor = null, IRandomNumberGenerator? random = null)
        {
            return executor is null ? this.executor.TryScore(neighbors, quality, random ?? this.random) : null;
        }

        public int CountCandidateWork(IReadOnlyList<ObjectiveVector>? result) => result?.Count ?? 0;

        public int CountScoredNeighbors(IReadOnlyList<ObjectiveVector>? result) => CountCandidateWork(result);
    }

    private sealed class WrappedExecutor<TCandidate, TWrapper>(IExecutor executor, TWrapper wrapper)
        : WrappingExecutor<IEvaluationExecutor<TCandidate>, TWrapper>(executor, wrapper), IEvaluationExecutor<TCandidate>
        where TWrapper : struct, IInvocationWrapper
    {
        public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
            Wrapper.Invoke<Invocation<TCandidate>, IReadOnlyList<ObjectiveVector>>(new(Executor, candidates, random));

        public IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return Wrapper.Invoke<ScoringInvocation<TCandidate>, IReadOnlyList<ObjectiveVector>?>(
                new(Executor, neighbors, quality, random));
        }

        public IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return Wrapper.Invoke<Invocation<TCandidate>, IReadOnlyList<ObjectiveVector>>(
                new(Executor, candidates, random, isWithinLimit: true));
        }
    }

    private sealed class RoutedExecutor<TCandidate>(WeightedRouter<IExecutor> children)
        : RoutingExecutor<IEvaluationExecutor<TCandidate>>(children), IEvaluationExecutor<TCandidate>
    {
        public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
            Children.Route(candidates, random, (child, batch, batchRandom) => child.Evaluate(batch, batchRandom));

        public IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var routed = Children.Route<TCandidate, ObjectiveVector?>(candidates, random, (child, batch, batchRandom) =>
            {
                var evaluated = child.EvaluateWithinLimit(batch, batchRandom);
                return [.. evaluated, .. Enumerable.Repeat<ObjectiveVector?>(null, batch.Count - evaluated.Count)];
            });
            return [.. routed.TakeWhile(static quality => quality is not null).Select(static quality => quality!)];
        }

        // The candidates of one batch go to different evaluators, so no single one knows how the current solution was rated.
        public IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }
    }
}
