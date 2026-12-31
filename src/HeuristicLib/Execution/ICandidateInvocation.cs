namespace HEAL.HeuristicLib.Execution;

/// <summary>One call to an executor's operation method whose items are candidates, with access to those candidates.</summary>
/// <remarks>
/// An <see cref="IInvocation{TResult}"/> can only repeat a call with all its arguments. This one can also run the operation
/// on other candidates, such as a part of them. An operation implements both on the same private struct.
/// </remarks>
public interface ICandidateInvocation<TCandidate, TResult>
{
    /// <summary>The candidates passed to this call.</summary>
    IReadOnlyList<TCandidate> Candidates { get; }

    /// <summary>The random number generator passed to this call.</summary>
    IRandomNumberGenerator Random { get; }

    /// <summary>Calls the operation method, optionally on other candidates, another executor or another random number generator.</summary>
    /// <remarks>
    /// May be called more than once. A null argument keeps the call's candidates, the wrapped executor or the call's random
    /// number generator. Another executor must implement the same operation; it runs against the problem it was bound to.
    /// </remarks>
    IReadOnlyList<TResult> Proceed(IReadOnlyList<TCandidate>? candidates = null, IExecutor? executor = null, IRandomNumberGenerator? random = null);
}
