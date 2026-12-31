using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

/// <summary>Base for an operation's wrapping executor, which passes each call of the executor it wraps to an invocation wrapper.</summary>
/// <remarks>
/// An operation's <see cref="IOperation{TSelf}.Wrap{TCandidate, TSearchState, TWrapper}"/> returns
/// a sealed class that derives from this base and implements the operation's executor interface. Its named method, such
/// as Mutate, passes each call to <see cref="Wrapper"/> as the operation's invocation over <see cref="Executor"/>. The
/// wrapper is an <see cref="IInvocationWrapper"/>, or an <see cref="ICandidateInvocationWrapper{TCandidate}"/> for
/// <see cref="ICandidateInputOperation{TSelf}.WrapCandidates{TCandidate, TSearchState, TWrapper}"/>.
/// </remarks>
/// <param name="executor">The executor to wrap, which implements <typeparamref name="TExecutor"/>.</param>
/// <param name="wrapper">The wrapper that receives each call.</param>
public abstract class WrappingExecutor<TExecutor, TWrapper>(IExecutor executor, TWrapper wrapper)
    where TExecutor : class, IExecutor
    where TWrapper : struct
{
    /// <summary>The wrapped executor, typed as the operation's executor interface.</summary>
    protected TExecutor Executor { get; } = (TExecutor)executor;

    /// <summary>The wrapper that receives each call.</summary>
    protected TWrapper Wrapper { get; } = wrapper;
}
