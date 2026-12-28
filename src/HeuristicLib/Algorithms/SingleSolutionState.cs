namespace HEAL.HeuristicLib;

public record SingleSolutionState<T> : PopulationState<T>, IBestSolutionState<SingleSolutionState<T>, T>
{
    public EvaluatedCandidate<T> EvaluatedCandidate => Population.EvaluatedCandidates.Single();

    EvaluatedCandidate<T> IBestSolutionState<SingleSolutionState<T>, T>.Best => EvaluatedCandidate;

    static SingleSolutionState<T> IBestSolutionState<SingleSolutionState<T>, T>.StartFrom(EvaluatedCandidate<T> solution)
    {
        return SingleSolutionState.From(solution);
    }
}

public static class SingleSolutionState
{
    public static SingleSolutionState<TCandidate> From<TCandidate>(EvaluatedCandidate<TCandidate> evaluatedCandidate) =>
        new() { Population = Population.From([evaluatedCandidate]) };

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
