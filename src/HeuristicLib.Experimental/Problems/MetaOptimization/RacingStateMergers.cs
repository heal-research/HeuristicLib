namespace HEAL.HeuristicLib.MetaOptimization;

public interface IRacingStateMerger<TCandidate, TSearchState>
    where TSearchState : PopulationState<TCandidate>
{
    TSearchState Merge(IReadOnlyList<TSearchState> states, ObjectiveDirections objective);
}

public sealed record DelegatingRacingStateMerger<TCandidate, TSearchState>(Func<IReadOnlyList<TSearchState>, ObjectiveDirections, TSearchState> MergeFunc)
    : IRacingStateMerger<TCandidate, TSearchState>
    where TSearchState : PopulationState<TCandidate>
{
    public TSearchState Merge(IReadOnlyList<TSearchState> states, ObjectiveDirections objective) =>
        MergeFunc(states, objective);
}

/// <summary>Merges the states into one population of their best candidates.</summary>
/// <param name="PopulationSize">
/// The number of candidates to keep, or <see langword="null"/> to keep as many as the first state holds. The expected
/// value is positive, and merging rejects others.
/// </param>
public sealed record BestPopulationStateMerger<TCandidate>(int? PopulationSize = null)
    : IRacingStateMerger<TCandidate, PopulationState<TCandidate>>
{
    public PopulationState<TCandidate> Merge(IReadOnlyList<PopulationState<TCandidate>> states, ObjectiveDirections objective)
    {
        if (states.Count == 0)
            throw new ArgumentException("At least one state is required.", nameof(states));

        var targetSize = PopulationSize ?? states[0].Population.EvaluatedCandidates.Count;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetSize);

        var selected = states.SelectMany(state => state.Population.EvaluatedCandidates)
                             .OrderBy(candidate => candidate.ObjectiveVector, objective.GetRequiredTotalOrder())
                             .Take(targetSize);

        return Population.From(selected).ToPopulationState();
    }
}
