namespace HEAL.HeuristicLib.Execution;

/// <summary>Adds behavior around calls whose items are candidates, with access to those candidates.</summary>
/// <remarks>
/// An <see cref="IInvocationWrapper"/> repeats or redirects a whole call without seeing its items. This wrapper also
/// receives the candidates, so it can split them or compare them with the results. An operation builds it into the executor
/// from <see cref="ICandidateInputOperation{TSelf}.WrapCandidates{TCandidate, TSearchState, TWrapper}"/>. Implement it as a
/// small immutable struct, like an <see cref="IInvocationWrapper"/>.
/// </remarks>
public interface ICandidateInvocationWrapper<TCandidate>
{
    /// <summary>Performs one invocation and returns one result for each candidate, in the order of the candidates.</summary>
    IReadOnlyList<TResult> Invoke<TInvocation, TResult>(TInvocation invocation)
        where TInvocation : struct, ICandidateInvocation<TCandidate, TResult>;
}
