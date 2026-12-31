namespace HEAL.HeuristicLib.Execution;

/// <summary>Adds behavior around calls whose items are candidates, with access to those candidates.</summary>
/// <remarks>
/// An <see cref="IInvocationWrapper"/> repeats or redirects a whole call without seeing its items. This wrapper also
/// receives the candidates, so it can split them or compare them with the results. An operation passes each call of the
/// executor from <see cref="ICandidateInputOperation{TSelf}.WrapCandidates{TCandidate, TSearchState}"/> to it.
/// </remarks>
public interface ICandidateInvocationWrapper<TCandidate>
{
    /// <summary>Performs one call and returns one result for each candidate, in the order of the candidates.</summary>
    /// <param name="executor">The wrapped executor, typed as the operation's executor interface.</param>
    /// <param name="candidates">The candidates of the call.</param>
    /// <param name="random">The call's random number generator.</param>
    /// <param name="call">Runs the operation's method on an executor of this operation.</param>
    IReadOnlyList<TResult> Invoke<TExecutor, TResult>(TExecutor executor, IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random,
        Func<TExecutor, IReadOnlyList<TCandidate>, IRandomNumberGenerator, IReadOnlyList<TResult>> call)
        where TExecutor : class, IExecutor;
}
