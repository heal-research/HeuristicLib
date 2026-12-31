using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns its input unchanged, such as the parents of a mutator or the state of an interceptor.</summary>
/// <remarks>It draws no random numbers. It exists for every operation whose result is a valid input for its next call.</remarks>
[Configuration("NoChangeOperator")]
public sealed record NoChangeOperator<TOperation, TCandidate> : Operator<TOperation, TCandidate>, IOperatorContract<TCandidate>
    where TOperation : IChainableOperation<TOperation>
{
    public static readonly NoChangeOperator<TOperation, TCandidate> Instance = new();

    /// <summary>Keeps every invariant, because the candidates do not change.</summary>
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => true;

    // A chain without steps returns its input.
    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.Chain<TCandidate, TSearchState>([], scope.CancellationToken);
}
