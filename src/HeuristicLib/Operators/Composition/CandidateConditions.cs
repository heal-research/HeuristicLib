using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Decides for one candidate whether an operator applies to it.</summary>
public interface ICandidateCondition<TCandidate> : IConfigurationNode
{
    bool Holds(TCandidate candidate, IProblem<TCandidate, ISearchSpace<TCandidate>> problem);

    /// <summary>
    /// Whether the condition holds for every candidate outside the search space. Validation then counts a repair under this
    /// condition as one that always runs.
    /// </summary>
    bool HoldsOutsideTheSearchSpace => false;
}

/// <summary>Holds for candidates that are not in the problem's search space, which are the ones a repair has to change.</summary>
[Configuration("OutsideSearchSpaceCondition")]
public sealed record OutsideSearchSpaceCondition<TCandidate> : ICandidateCondition<TCandidate>
{
    public bool Holds(TCandidate candidate, IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => !problem.SearchSpace.Contains(candidate);

    public bool HoldsOutsideTheSearchSpace => true;
}

/// <summary>Holds for candidates that are in the problem's search space.</summary>
[Configuration("InSearchSpaceCondition")]
public sealed record InSearchSpaceCondition<TCandidate> : ICandidateCondition<TCandidate>
{
    public bool Holds(TCandidate candidate, IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => problem.SearchSpace.Contains(candidate);
}
