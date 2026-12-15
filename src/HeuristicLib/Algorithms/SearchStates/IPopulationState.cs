namespace HEAL.HeuristicLib.Algorithms;

/// <summary>A search state that holds a population of evaluated candidates.</summary>
/// <remarks>
/// Analyzers and terminators that only read the population accept every state that implements it, such as
/// <see cref="PopulationState{TCandidate}"/>. A state with more structure, such as layers, gives all its candidates as one
/// population.
/// </remarks>
public interface IPopulationState<TCandidate> : ISearchState
{
    /// <summary>The evaluated candidates of the state.</summary>
    Population<TCandidate> Population { get; }
}
