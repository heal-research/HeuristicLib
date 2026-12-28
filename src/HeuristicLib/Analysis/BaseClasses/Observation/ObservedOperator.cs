using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>Records each successful call of its child into a receiver, such as a trace analyzer.</summary>
/// <typeparam name="TOperation">The operation of the child.</typeparam>
/// <typeparam name="TCandidate">The candidate type.</typeparam>
/// <typeparam name="TObservation">What is recorded, such as the mutations or the evaluations.</typeparam>
/// <remarks>
/// Each call produces one <typeparamref name="TObservation"/> with the call's inputs and outputs, and the receiver
/// receives it. Each operation offers this wrapper as <c>Observed</c> beside its <c>Invocations</c>, such as
/// <c>mutator.Observed(trace)</c>.
/// </remarks>
[Configuration("ObservedOperator")]
public sealed record ObservedOperator<TOperation, TCandidate, [ConfigurationChoice("Observation")] TObservation> : WrappingOperator<TOperation, TCandidate>
    where TOperation : IOperation<TOperation>
    where TObservation : IInvocationObservation<TOperation, TCandidate, TObservation>
{
    public ObservedOperator(IOperator<TOperation, TCandidate> childOperator, IObservationReceiver<TObservation> receiver)
        : base(childOperator)
    {
        Receiver = receiver;
    }

    /// <summary>Receives what is recorded, such as a trace analyzer.</summary>
    public IObservationReceiver<TObservation> Receiver { get; init; }

    public static Parameter<ObservedOperator<TOperation, TCandidate, TObservation>, IObservationReceiver<TObservation>> ReceiverParameter { get; } =
        new(nameof(Receiver), static observed => observed.Receiver, static (observed, value) => observed with { Receiver = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [ReceiverParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        return TObservation.Wrap<TSearchState>(scope.ResolveOperator(ChildOperator), ChildOperator, Receiver.CreateRecorder(scope.Results), scope.Problem);
    }
}
