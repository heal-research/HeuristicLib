using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns every candidate unchanged.</summary>
[Configuration("NoChangeRefiner")]
public record NoChangeRefiner<TCandidate> : SingleCandidateRefiner<TCandidate>, IOperatorContract<TCandidate>
{
    public static readonly NoChangeRefiner<TCandidate> Instance = new();

    /// <summary>Keeps every invariant, because the candidates do not change.</summary>
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => true;

    public override TCandidate RefineCandidate(TCandidate candidate, IRandomNumberGenerator random) => NoChangeRefiner.Refine(candidate, random);
}

public static class NoChangeRefiner
{
    public static NoChangeRefiner<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => NoChangeRefiner<TCandidate>.Instance;

    public static TCandidate Refine<TCandidate>(TCandidate candidate, IRandomNumberGenerator random) => candidate;
}
