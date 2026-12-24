using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Retries consecutive pairs with equal objective vectors, falling back to equal-vector pairs after the last attempt.
/// </summary>
/// <remarks>
/// Described as selecting parents with different fitness values by Gustafson, Burke and Krasnogor (2005), On Improving
/// Genetic Programming for Symbolic Regression, IEEE Congress on Evolutionary Computation. The bounded retries and the
/// fallback to equal pairs are specific to this implementation.
/// </remarks>
[Configuration("DistinctParentPairsSelector")]
public record DistinctParentPairsSelector<TCandidate>
    : WrappingOperator<Selection, TCandidate>
{
    public DistinctParentPairsSelector(IOperator<Selection, TCandidate> childOperator, int maximumAttempts)
        : base(childOperator)
    {
        MaximumAttempts = maximumAttempts;
    }

    /// <summary>The number of child selections tried before equal-vector pairs are accepted. The expected value is positive.</summary>
    /// <remarks>Zero or less makes one selection without a retry, like one.</remarks>
    public int MaximumAttempts { get; init; }

    public static Parameter<DistinctParentPairsSelector<TCandidate>, int> MaximumAttemptsParameter { get; } =
        new(nameof(MaximumAttempts), static selector => selector.MaximumAttempts, static (selector, value) => selector with { MaximumAttempts = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MaximumAttemptsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var childSelector = scope.Resolve(ChildOperator);
        return new Executor(childSelector, Math.Max(MaximumAttempts, 1));
    }

    private sealed class Executor(ISelectionExecutor<TCandidate> childSelector, int maximumAttempts)
        : SelectionExecutor<TCandidate>
    {
        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, int count, IRandomNumberGenerator random)
        {
            var selectedParents = 0;
            var poolCount = 0;
            var pairedCount = count - (count % 2);

            var selected = new EvaluatedCandidate<TCandidate>[count];
            var parentsPool = new EvaluatedCandidate<TCandidate>[count];
            IReadOnlyList<EvaluatedCandidate<TCandidate>> parents = [];
            for (var attempts = 1; attempts <= maximumAttempts && (attempts == 1 || selectedParents < pairedCount); attempts++)
            {
                parents = childSelector.Select(population, count, random.Fork(attempts));
                for (int indexParent1 = 0, indexParent2 = 1; indexParent1 < parents.Count - 1 && selectedParents < pairedCount; indexParent1 += 2, indexParent2 += 2)
                {
                    var qualityParent1 = parents[indexParent1].ObjectiveVector;
                    var qualityParent2 = parents[indexParent2].ObjectiveVector;

                    if (!qualityParent1.Equals(qualityParent2))
                    {
                        selected[selectedParents++] = parents[indexParent1];
                        selected[selectedParents++] = parents[indexParent2];
                    }
                    else if (attempts == maximumAttempts && poolCount < count - selectedParents)
                    {
                        parentsPool[poolCount++] = parents[indexParent1];
                        parentsPool[poolCount++] = parents[indexParent2];
                    }
                }
            }

            // A child selector may return fewer candidates than requested, so fill only from what it supplied.
            var fromPool = Math.Min(poolCount, pairedCount - selectedParents);
            Array.Copy(parentsPool, 0, selected, selectedParents, fromPool);
            selectedParents += fromPool;

            // An odd count leaves one candidate without a partner; keep the trailing candidate of the last selection.
            if (pairedCount < count && parents.Count > pairedCount)
                selected[selectedParents++] = parents[pairedCount];

            return selectedParents == count ? selected : selected[..selectedParents];
        }
    }
}

public static class DistinctParentPairsSelector
{
    public static DistinctParentPairsSelector<TCandidate> Create<TCandidate>(IOperator<Selection, TCandidate> selector, int maximumAttempts) => new(selector, maximumAttempts);
}

public static class DistinctParentPairsSelectorExtensions
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        public DistinctParentPairsSelector<TCandidate> DistinctParentPairs(int maximumAttempts) => DistinctParentPairsSelector.Create(selector, maximumAttempts);
    }
}
