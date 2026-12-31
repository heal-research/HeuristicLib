using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Decides for one candidate whether an operator applies to it.</summary>
public interface ICandidateCondition<TCandidate> : IConfigurationNode
{
    bool Holds(TCandidate candidate, IProblem<TCandidate, ISearchSpace<TCandidate>> problem);

    /// <summary>
    /// Whether the condition holds for every candidate outside the search space. Validation then counts a repair under this
    /// condition as one that always runs.
    /// </summary>
    bool HoldsOutsideTheSearchSpace => false;
}

/// <summary>Holds for candidates that are not in the problem's search space, which are the ones a repair has to change.</summary>
[Configuration("OutsideSearchSpaceCondition")]
public sealed record OutsideSearchSpaceCondition<TCandidate> : ICandidateCondition<TCandidate>
{
    public bool Holds(TCandidate candidate, IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => !problem.SearchSpace.Contains(candidate);

    public bool HoldsOutsideTheSearchSpace => true;
}

/// <summary>Holds for candidates that are in the problem's search space.</summary>
[Configuration("InSearchSpaceCondition")]
public sealed record InSearchSpaceCondition<TCandidate> : ICandidateCondition<TCandidate>
{
    public bool Holds(TCandidate candidate, IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => problem.SearchSpace.Contains(candidate);
}

/// <summary>What the conditional operators share: runs two parts of a batch separately and restores the order.</summary>
internal static class ConditionalBatch
{
    public static IReadOnlyList<TResult> Run<TItem, TResult>(IReadOnlyList<TItem> items, Func<TItem, bool> condition, IRandomNumberGenerator random,
        Func<IReadOnlyList<TItem>, IRandomNumberGenerator, IReadOnlyList<TResult>> matching, Func<IReadOnlyList<TItem>, IRandomNumberGenerator, IReadOnlyList<TResult>> otherwise)
    {
        var holds = items.Select(condition).ToArray();
        var results = new TResult[items.Count];
        Scatter(true, matching);
        Scatter(false, otherwise);
        return results;

        void Scatter(bool part, Func<IReadOnlyList<TItem>, IRandomNumberGenerator, IReadOnlyList<TResult>> run)
        {
            var positions = Enumerable.Range(0, items.Count).Where(i => holds[i] == part).ToArray();
            if (positions.Length == 0)
                return;
            var partResults = run([.. positions.Select(i => items[i])], random.Fork(part ? 0 : 1));
            if (partResults.Count != positions.Length)
                throw new InvalidOperationException($"The operator returned {partResults.Count} results for {positions.Length} candidates. A condition needs one result per candidate.");
            foreach (var (index, position) in positions.Index())
                results[position] = partResults[index];
        }
    }
}
