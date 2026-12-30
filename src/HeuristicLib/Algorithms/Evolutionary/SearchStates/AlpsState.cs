using HEAL.HeuristicLib.Algorithms;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>The population of an <see cref="AlpsGeneticAlgorithm{TCandidate}"/> after one generation, in layers from youngest to oldest.</summary>
public record AlpsState<TCandidate> : SearchState, IPopulationState<TCandidate>
{
    /// <summary>The open layers. Each holds at most the algorithm's layer size.</summary>
    /// <remarks>
    /// A layer has fewer members after some of them moved to the next layer, and none when all of them did. The next
    /// generation fills it up again.
    /// </remarks>
    public required ValueArray<Population<AgedCandidate<TCandidate>>> Layers { get; init; }

    /// <summary>The number of generations that led to this state. The initial state has zero.</summary>
    /// <remarks>
    /// It decides when layers open and when the bottom layer is reseeded, and gives the ages of the candidates. A run that
    /// starts from this state continues that schedule.
    /// </remarks>
    public int Generation { get; init; }

    /// <summary>The problem's candidates of all layers, from the youngest layer to the oldest.</summary>
    /// <remarks>
    /// Analyzers and terminators that read a population see these, without their birth generations. The aged candidates
    /// are in <see cref="AgedPopulation"/>. Each read builds a new population.
    /// </remarks>
    public Population<TCandidate> Population =>
        HEAL.HeuristicLib.Population.From(Layers.SelectMany(layer => layer.EvaluatedCandidates).Select(member => EvaluatedCandidate.From(member.Candidate.Candidate, member.ObjectiveVector)));

    /// <summary>The aged candidates of all layers, from the youngest layer to the oldest.</summary>
    /// <remarks>
    /// These are the members of <see cref="Layers"/> themselves, so <see cref="GetAge"/> gives their ages. Each read builds a
    /// new population.
    /// </remarks>
    public Population<AgedCandidate<TCandidate>> AgedPopulation => HEAL.HeuristicLib.Population.From(Layers.SelectMany(layer => layer.EvaluatedCandidates));

    /// <summary>Returns the number of generations the genetic material of <paramref name="candidate"/> has been in the population.</summary>
    /// <remarks>A candidate created at random in this state's generation has age zero.</remarks>
    public double GetAge(AgedCandidate<TCandidate> candidate) => Generation - candidate.BirthGeneration;
}
