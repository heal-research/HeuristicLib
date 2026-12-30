namespace HEAL.HeuristicLib;

/// <summary>Leaves the candidate as it is, which is what a mutator does with a candidate it has no move for.</summary>
public readonly record struct NoMove<TCandidate> : IMove<TCandidate>
{
    public TCandidate Apply(TCandidate candidate) => candidate;
}
