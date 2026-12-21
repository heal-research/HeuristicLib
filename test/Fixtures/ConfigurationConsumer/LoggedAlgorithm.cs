using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer's wrapper that declares no search state of its own.</summary>
[Configuration("Consumer.LoggedAlgorithm")]
public sealed record LoggedAlgorithm<TCandidate, TSearchState> : WrappingAlgorithm<TCandidate, TSearchState>
    where TSearchState : class, ISearchState
{
    public LoggedAlgorithm(IAlgorithm<TCandidate, TSearchState> childAlgorithm)
        : base(childAlgorithm)
    {
    }

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        return scope.Resolve(ChildAlgorithm);
    }
}
