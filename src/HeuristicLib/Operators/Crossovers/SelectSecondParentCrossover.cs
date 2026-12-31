using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns the second parent of each pair unchanged.</summary>
[Configuration("SelectSecondParentCrossover")]
public record SelectSecondParentCrossover<TCandidate>
    : SingleCandidateCrossover<TCandidate>, IOperatorContract<TCandidate>
{
    public static readonly SelectSecondParentCrossover<TCandidate> Instance = new();

    /// <summary>Keeps every invariant, because it returns one of the parents.</summary>
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => true;

    public override TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random) => SelectSecondParentCrossover.Cross(parents, random);
}

public static class SelectSecondParentCrossover
{
    public static SelectSecondParentCrossover<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => SelectSecondParentCrossover<TCandidate>.Instance;

    public static TCandidate Cross<TCandidate>(Parents<TCandidate> parents, IRandomNumberGenerator random) => parents.Parent2;
}
