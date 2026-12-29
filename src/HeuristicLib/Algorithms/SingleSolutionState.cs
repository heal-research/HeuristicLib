namespace HEAL.HeuristicLib;

public record SingleSolutionState<T> : PopulationState<T>
{
    public EvaluatedCandidate<T> EvaluatedCandidate
    {
        get
        {
            var span = Population.EvaluatedCandidates.AsSpan();
            if (span.Length == 1)
                return span[0];

            throw new InvalidOperationException(span.Length == 0
                ? "Sequence contains no elements"
                : "Sequence contains more than one element");
        }
    }
}

public static class SingleSolutionState
{
    public static SingleSolutionState<TCandidate> From<TCandidate>(EvaluatedCandidate<TCandidate> evaluatedCandidate) =>
        new() { Population = new Population<TCandidate>(ValueArray.Create(evaluatedCandidate)) };

    public static SingleSolutionState<TCandidate> From<TCandidate>(TCandidate candidate, ObjectiveVector objectiveVector) =>
        EvaluatedCandidate.From(candidate, objectiveVector).ToSingleSolutionState();
}

public static class SingleSolutionStateExtensions
{
    extension<TCandidate>(EvaluatedCandidate<TCandidate> evaluatedCandidate)
    {
        public SingleSolutionState<TCandidate> ToSingleSolutionState() => SingleSolutionState.From(evaluatedCandidate);
    }
}
