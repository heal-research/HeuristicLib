using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>The aged candidates whose problem's candidates belong to <see cref="SearchSpace"/>, whatever their birth generation.</summary>
/// <remarks>
/// An <see cref="AlpsGeneticAlgorithm{TCandidate}"/> resolves its selector over this search space, because the selector
/// sees its aged candidates. It states no invariants, since no operator changes aged candidates.
/// </remarks>
internal sealed record AgedSearchSpace<TCandidate>(ISearchSpace<TCandidate> SearchSpace) : ISearchSpace<AgedCandidate<TCandidate>>
{
    public bool Contains(AgedCandidate<TCandidate> candidate)
    {
        return SearchSpace.Contains(candidate.Candidate);
    }
}
