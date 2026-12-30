namespace HEAL.HeuristicLib;

public enum OperatorCountMetric
{
    Invocations,
    Candidates,

    /// <summary>
    /// The part of <see cref="Candidates"/> that an evaluator scored from a change instead of evaluating it in full. It is
    /// zero for every other operation.
    /// </summary>
    ScoredNeighbors,
}
