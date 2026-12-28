using System.Buffers;
using System.Runtime.InteropServices;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Reuses the cached objective vector of a candidate with an equal key instead of evaluating again.</summary>
[Configuration("KeyedCachingEvaluator")]
public record CachingEvaluator<TCandidate, TKey>
    : WrappingOperator<Evaluation, TCandidate>
    where TCandidate : notnull
    where TKey : notnull
{
    /// <summary>
    /// Gets the strategy that selects a candidate's cache key. Candidates that produce equal keys share one cached
    /// objective vector. Only use a key selector whose equal keys identify candidates that are interchangeable for
    /// evaluation.
    /// </summary>
    public ICacheKeySelector<TCandidate, TKey> KeySelector { get; init; }

    /// <summary>
    /// Gets the maximum number of cached evaluation results, or <see langword="null"/> when the cache has no configured size limit.
    /// The expected value is positive.
    /// </summary>
    /// <remarks>
    /// Zero or less keeps nothing between calls, so every call evaluates its candidates through the child. Candidates
    /// with equal keys within one call are still evaluated once.
    /// </remarks>
    public long? SizeLimit { get; init; }

    public static Parameter<CachingEvaluator<TCandidate, TKey>, ICacheKeySelector<TCandidate, TKey>> KeySelectorParameter { get; } =
        new(nameof(KeySelector), static evaluator => evaluator.KeySelector, static (evaluator, value) => evaluator with { KeySelector = value });

    public static Parameter<CachingEvaluator<TCandidate, TKey>, long?> SizeLimitParameter { get; } =
        new(nameof(SizeLimit), static evaluator => evaluator.SizeLimit, static (evaluator, value) => evaluator with { SizeLimit = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [KeySelectorParameter, SizeLimitParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public CachingEvaluator(IOperator<Evaluation, TCandidate> childOperator, ICacheKeySelector<TCandidate, TKey> keySelector)
        : base(childOperator)
    {
        KeySelector = keySelector;
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var cache = new EvaluationCache<TKey>(SizeLimit is long limit ? Math.Max(limit, 0) : null);
        var childEvaluator = scope.Resolve(ChildOperator);
        return new Executor(childEvaluator, KeySelector, cache);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> childEvaluator, ICacheKeySelector<TCandidate, TKey> keySelector, EvaluationCache<TKey> cache)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var n = candidates.Count;
            if (n == 0)
                return [];

            if (n == 1)
            {
                var single = candidates[0];
                var singleKey = keySelector.SelectKey(single);
                if (cache.TryGet(singleKey, out var cachedSingle))
                    return [cachedSingle];

                var evaluatedSingle = childEvaluator.Evaluate(candidates, random);
                if (evaluatedSingle.Count != 1)
                {
                    throw new InvalidOperationException(
                        $"The evaluator returned {evaluatedSingle.Count} objective vectors for 1 distinct cache misses.");
                }

                cache.Set(singleKey, evaluatedSingle[0]);
                return evaluatedSingle;
            }

            var results = new ObjectiveVector[n];
            List<TCandidate>? uncachedCandidates = null;
            List<TKey>? uncachedKeys = null;
            Dictionary<TKey, int>? uncachedMap = null;
            int[]? missSlots = null;
            try
            {
                for (var i = 0; i < n; i++)
                {
                    var candidate = candidates[i];
                    var key = keySelector.SelectKey(candidate);

                    if (cache.TryGet(key, out var cached))
                    {
                        results[i] = cached;
                        if (missSlots is not null)
                            missSlots[i] = -1;
                        continue;
                    }

                    if (missSlots is null)
                    {
                        var initialCapacity = Math.Min(n - i, 16);
                        uncachedCandidates = new List<TCandidate>(initialCapacity);
                        uncachedKeys = new List<TKey>(initialCapacity);
                        uncachedMap = new Dictionary<TKey, int>(initialCapacity);
                        missSlots = ArrayPool<int>.Shared.Rent(n);
                        missSlots.AsSpan(0, i).Fill(-1);
                    }

                    ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(uncachedMap!, key, out var exists);
                    if (!exists)
                    {
                        slot = uncachedCandidates!.Count;
                        uncachedCandidates.Add(candidate);
                        uncachedKeys!.Add(key);
                    }

                    missSlots[i] = slot;
                }

                if (uncachedCandidates is null)
                    return results;

                var newObjectiveVectors = childEvaluator.Evaluate(uncachedCandidates, random);
                if (newObjectiveVectors.Count != uncachedKeys!.Count)
                {
                    throw new InvalidOperationException(
                        $"The evaluator returned {newObjectiveVectors.Count} objective vectors "
                        + $"for {uncachedKeys.Count} distinct cache misses.");
                }

                cache.SetBatch(uncachedKeys, newObjectiveVectors);

                for (var i = 0; i < n; i++)
                {
                    var slot = missSlots![i];
                    if (slot >= 0)
                        results[i] = newObjectiveVectors[slot];
                }

                return results;
            }
            finally
            {
                if (missSlots is not null)
                    ArrayPool<int>.Shared.Return(missSlots);
            }
        }
    }
}

/// <summary>Reuses the cached objective vector of an equal candidate instead of evaluating again.</summary>
[Configuration("CachingEvaluator")]
public sealed record CachingEvaluator<TCandidate>
    : CachingEvaluator<TCandidate, TCandidate>
    where TCandidate : notnull
{
    public CachingEvaluator(IOperator<Evaluation, TCandidate> childOperator)
        : base(childOperator, CacheKeySelection<TCandidate>.Identity)
    {
    }
}

/// <summary>
/// Selects the stable key by which candidate evaluations are cached.
/// </summary>
public interface ICacheKeySelector<TCandidate, out TKey> : IConfigurationNode
    where TKey : notnull
{
    /// <summary>
    /// Selects the cache key for <paramref name="candidate"/>.
    /// Candidates that produce equal keys share one cached objective vector.
    /// </summary>
    TKey SelectKey(TCandidate candidate);
}

/// <summary>Uses the candidate itself as its cache key.</summary>
[Configuration("IdentityCacheKeySelector")]
public sealed record IdentityCacheKeySelector<TCandidate> : ICacheKeySelector<TCandidate, TCandidate>
    where TCandidate : notnull
{
    public TCandidate SelectKey(TCandidate candidate) => candidate;
}

public static class CacheKeySelection<TCandidate>
    where TCandidate : notnull
{
    public static IdentityCacheKeySelector<TCandidate> Identity { get; } = new();
}

public static class CachingEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
        where TCandidate : notnull
    {
        public CachingEvaluator<TCandidate, TKey> Cached<TKey>(ICacheKeySelector<TCandidate, TKey> keySelector, long? sizeLimit = null) where TKey : notnull =>
            new(evaluator, keySelector) { SizeLimit = sizeLimit };

        public CachingEvaluator<TCandidate> Cached(long? sizeLimit = null) =>
            new(evaluator) { SizeLimit = sizeLimit };
    }
}
