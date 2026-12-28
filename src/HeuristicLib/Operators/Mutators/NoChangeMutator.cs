using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns every parent unchanged.</summary>
[Configuration("NoChangeMutator")]
public record NoChangeMutator<TCandidate> : StatelessMutator<TCandidate>, IMutationExecutor<TCandidate>
{
    public static readonly NoChangeMutator<TCandidate> Instance = new();

    public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => parents;

    Neighbors<TCandidate> IMutationExecutor<TCandidate>.DrawNeighbors(TCandidate current, int count, IRandomNumberGenerator random)
    {
        return Neighbors.Unchanged(current, count);
    }
}

public static class NoChangeMutator
{
    public static NoChangeMutator<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => NoChangeMutator<TCandidate>.Instance;

    public static TCandidate Mutate<TCandidate>(TCandidate parent, IRandomNumberGenerator random) => parent;
}
