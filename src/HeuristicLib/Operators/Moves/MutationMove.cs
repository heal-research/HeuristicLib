namespace HEAL.HeuristicLib;

/// <summary>The step from a candidate to a finished mutant of it, for a mutator that does not say what it changed.</summary>
/// <remarks>
/// The move holds the mutant, so it belongs to the candidate that was mutated: applied to another candidate it still
/// leads to <paramref name="Mutant"/>.
/// </remarks>
public readonly record struct MutationMove<TCandidate>(TCandidate Mutant) : IMove<TCandidate>
{
    public TCandidate Apply(TCandidate candidate) => Mutant;
}
