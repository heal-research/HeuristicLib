using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>
/// One successful interception call, with the search state passed to the interceptor as its untransformed state and the
/// state it returned.
/// </summary>
/// <remarks>
/// The search space and problem are read at the candidate's interfaces, so an observation fits every run over the
/// candidate.
/// </remarks>
[ConfigurationOption("Interception")]
public sealed record InterceptionObservation<TCandidate, TSearchState>(
    IOperator<Interception<TSearchState>, TCandidate> Interceptor,
    TSearchState UntransformedState,
    TSearchState? PreviousState,
    TSearchState State,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Interception<TSearchState>, TCandidate, InterceptionObservation<TCandidate, TSearchState>>
    where TSearchState : class, ISearchState
{
    static IExecutor IInvocationObservation<Interception<TSearchState>, TCandidate, InterceptionObservation<TCandidate, TSearchState>>.Wrap<TRunSearchState>(
        IExecutor executor, IOperator<Interception<TSearchState>, TCandidate> source, Action<InterceptionObservation<TCandidate, TSearchState>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor((IInterceptionExecutor<TSearchState>)executor, source, record, problem);

    private sealed class Executor(IInterceptionExecutor<TSearchState> executor,
        IOperator<Interception<TSearchState>, TCandidate> interceptor, Action<InterceptionObservation<TCandidate, TSearchState>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : InterceptionExecutor<TSearchState>
    {
        public override TSearchState Transform(TSearchState currentState, TSearchState? previousState, IRandomNumberGenerator random)
        {
            var state = executor.Transform(currentState, previousState, random);
            observe(new InterceptionObservation<TCandidate, TSearchState>(interceptor, currentState, previousState, state, problem.SearchSpace, problem));
            return state;
        }
    }
}
