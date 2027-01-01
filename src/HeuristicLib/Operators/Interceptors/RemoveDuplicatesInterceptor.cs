using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

public sealed partial record RemoveDuplicatesInterceptor<TCandidate, TSearchState>
    : StatelessInterceptor<TCandidate, TSearchState>
    where TSearchState : PopulationState<TCandidate>
{
    [Parameter(IsData = true)]
    public IEqualityComparer<TCandidate> Comparer { get; init; }

    public RemoveDuplicatesInterceptor(IEqualityComparer<TCandidate> comparer)
    {
        Comparer = comparer;
    }

    public override TSearchState Transform(TSearchState currentState, TSearchState? previousState, IRandomNumberGenerator random) =>
        RemoveDuplicatesInterceptor.Transform(currentState, previousState, Comparer);
}

public static class RemoveDuplicatesInterceptor
{
    public static TSearchState Transform<TCandidate, TSearchState>(TSearchState currentState, TSearchState? previousState, IEqualityComparer<TCandidate> comparer)
        where TSearchState : PopulationState<TCandidate>
    {
        var newSolutions = currentState.Population.EvaluatedCandidates.DistinctBy(s => s.Candidate, comparer).ToImmutableArray();
        return currentState with
        {
            Population = Population.From(newSolutions)
        };
    }
}
