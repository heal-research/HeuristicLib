using HEAL.HeuristicLib.Algorithms;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>The populations of an <see cref="IslandGeneticAlgorithm{TCandidate}"/> after one generation, one for each island.</summary>
public record IslandState<TCandidate> : SearchState, IPopulationState<TCandidate>
{
    /// <summary>The population of each island. An island keeps its position during a run.</summary>
    /// <remarks>
    /// After a migration, several islands can hold the same <see cref="EvaluatedCandidate{TCandidate}"/> instance.
    /// </remarks>
    public required ValueArray<Population<TCandidate>> Islands { get; init; }

    /// <summary>The number of generations that led to this state. The initial state has zero.</summary>
    /// <remarks>It decides when candidates migrate. A run that starts from this state continues that schedule.</remarks>
    public int Generation { get; init; }

    /// <summary>The candidates of all islands, from the first island to the last.</summary>
    /// <remarks>
    /// Analyzers and terminators that read a population see these. A candidate that is a member of several islands is in it
    /// once for each. Each read builds a new population.
    /// </remarks>
    public Population<TCandidate> Population => HEAL.HeuristicLib.Population.From(Islands.SelectMany(island => island.EvaluatedCandidates));
}
