namespace HEAL.HeuristicLib.Evolutionary;

public record OffspringSelectionState<TCandidate> : PopulationState<TCandidate>
{
    /// <summary>The number of generations that led to this population. The initial population has zero.</summary>
    /// <remarks>A run that starts from this state continues the comparison factor's schedule here.</remarks>
    public int Generation { get; init; }

    /// <summary>The factor this generation's offspring were compared with. The initial population has the first generation's factor.</summary>
    public double ComparisonFactor { get; init; }

    /// <summary>The number of offspring compared with their parents until this generation's population was full.</summary>
    /// <remarks>The last batch can hold more offspring. They are evaluated but not counted.</remarks>
    public long AttemptedOffspring { get; init; }

    /// <summary>The number of attempted offspring that beat their parents.</summary>
    public int SuccessfulOffspring { get; init; }

    /// <summary>Whether this generation reached the maximum selection pressure, which ends the run.</summary>
    public bool SelectionPressureLimitReached { get; init; }

    /// <summary>The attempted offspring per population member.</summary>
    public double SelectionPressure => AttemptedOffspring / (double)Population.EvaluatedCandidates.Count;

    /// <summary>The successful offspring per population member.</summary>
    public double SuccessRatio => SuccessfulOffspring / (double)Population.EvaluatedCandidates.Count;
}
