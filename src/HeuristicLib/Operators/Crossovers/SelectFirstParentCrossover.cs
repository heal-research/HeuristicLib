using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns the first parent of each pair unchanged.</summary>
[Configuration("SelectFirstParentCrossover")]
public record SelectFirstParentCrossover<TCandidate>
    : SingleCandidateCrossover<TCandidate>, IOperatorContract<TCandidate>
{
    public static readonly SelectFirstParentCrossover<TCandidate> Instance = new();

    /// <summary>Keeps every invariant, because it returns one of the parents.</summary>
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => true;

    public override TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random) => SelectFirstParentCrossover.Cross(parents, random);
}

public static class SelectFirstParentCrossover
{
    public static SelectFirstParentCrossover<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => SelectFirstParentCrossover<TCandidate>.Instance;

    public static TCandidate Cross<TCandidate>(Parents<TCandidate> parents, IRandomNumberGenerator random) => parents.Parent1;
}
