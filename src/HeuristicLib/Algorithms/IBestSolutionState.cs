namespace HEAL.HeuristicLib;

/// <summary>A search state that a single solution is enough to start from, and that knows the best solution found since.</summary>
/// <remarks>
/// It lets a search improve single solutions for another algorithm, see
/// <see cref="LocalSearch.LocalSearchRefiner{TCandidate, TSearchState}"/>. <see cref="SingleSolutionState{T}"/> implements it. A
/// search with a memory, such as a tabu list, implements it on a state of its own.
/// </remarks>
/// <typeparam name="TSelf">The state itself.</typeparam>
/// <typeparam name="TCandidate">The type of the solutions.</typeparam>
public interface IBestSolutionState<TSelf, TCandidate> : ISearchState
    where TSelf : class, IBestSolutionState<TSelf, TCandidate>
{
    /// <summary>Returns the state of a search that has just started from the solution and remembers nothing else.</summary>
    static abstract TSelf StartFrom(EvaluatedCandidate<TCandidate> solution);

    /// <summary>The best solution so far, which can be better than the one the search is at.</summary>
    EvaluatedCandidate<TCandidate> Best { get; }
}
