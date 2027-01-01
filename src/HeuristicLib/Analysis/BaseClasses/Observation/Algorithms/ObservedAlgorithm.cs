using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>Records each call or each yielded state of its child algorithm into a receiver, such as a trace analyzer.</summary>
/// <typeparam name="TCandidate">The candidate type.</typeparam>
/// <typeparam name="TSearchState">The state type of the algorithm.</typeparam>
/// <typeparam name="TObservation">What is recorded, such as the calls or the states the algorithm yields.</typeparam>
/// <remarks>
/// <typeparamref name="TObservation"/> says which boundary is observed. An algorithm offers this wrapper as <c>Observed</c>,
/// taking a receiver of its iterations or of its calls.
/// </remarks>
[Configuration("ObservedAlgorithm")]
public sealed partial record ObservedAlgorithm<TCandidate, TSearchState, [ConfigurationChoice("Observation")] TObservation>
    : WrappingAlgorithm<TCandidate, TSearchState>
    where TSearchState : class, ISearchState
    where TObservation : IAlgorithmObservation<TCandidate, TSearchState, TObservation>
{
    public ObservedAlgorithm(IAlgorithm<TCandidate, TSearchState> childAlgorithm, IObservationReceiver<TObservation> receiver)
        : base(childAlgorithm)
    {
        Receiver = receiver;
    }

    /// <summary>Receives what is recorded, such as a trace analyzer.</summary>
    [Parameter]
    public IObservationReceiver<TObservation> Receiver { get; init; }

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TObservation.Wrap(scope.Resolve(ChildAlgorithm), ChildAlgorithm, Receiver.CreateRecorder(scope.Results), scope.Problem);
}
