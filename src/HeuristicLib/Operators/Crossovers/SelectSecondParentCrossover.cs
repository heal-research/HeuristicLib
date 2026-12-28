using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns the second parent of each pair unchanged.</summary>
[Configuration("SelectSecondParentCrossover")]
public record SelectSecondParentCrossover<TCandidate>
    : SingleCandidateCrossover<TCandidate>
{
    public static readonly SelectSecondParentCrossover<TCandidate> Instance = new();

    public override TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random) => SelectSecondParentCrossover.Cross(parents, random);
}

public static class SelectSecondParentCrossover
{
    public static SelectSecondParentCrossover<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => SelectSecondParentCrossover<TCandidate>.Instance;

    public static TCandidate Cross<TCandidate>(Parents<TCandidate> parents, IRandomNumberGenerator random) => parents.Parent2;
}
