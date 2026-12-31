using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns every candidate unchanged.</summary>
[Configuration("NoChangeMutator")]
public record NoChangeMutator<TCandidate> : SingleCandidateMutator<TCandidate>, IOperatorContract<TCandidate>
{
    public static readonly NoChangeMutator<TCandidate> Instance = new();

    /// <summary>Keeps every invariant, because the candidates do not change.</summary>
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => true;

    public override TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random) => NoChangeMutator.Mutate(parent, random);
}

public static class NoChangeMutator
{
    public static NoChangeMutator<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => NoChangeMutator<TCandidate>.Instance;

    public static TCandidate Mutate<TCandidate>(TCandidate parent, IRandomNumberGenerator random) => parent;
}
