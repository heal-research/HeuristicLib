using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Runs a call on the child when the trigger fires and on <see cref="Otherwise"/> when it does not.</summary>
/// <remarks>
/// The trigger is checked once per call of this operator, which is not always once per iteration of the algorithm. Use a
/// trigger on a clock when the calls do not match the iterations.
/// </remarks>
[Configuration("TriggeredOperator")]
public sealed record TriggeredOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>
    where TOperation : IOperation<TOperation>
{
    public TriggeredOperator(IOperator<TOperation, TCandidate> childOperator, ITrigger trigger, IOperator<TOperation, TCandidate> otherwise) : base(childOperator)
    {
        Trigger = trigger;
        Otherwise = otherwise;
    }

    /// <summary>Decides for each call whether the child runs it.</summary>
    public ITrigger Trigger { get; init; }

    /// <summary>Runs the calls for which the trigger does not fire.</summary>
    public IOperator<TOperation, TCandidate> Otherwise { get; init; }

    public static Parameter<TriggeredOperator<TOperation, TCandidate>, ITrigger> TriggerParameter { get; } =
        new(nameof(Trigger), static owner => owner.Trigger, static (owner, value) => owner with { Trigger = value });

    public static Parameter<TriggeredOperator<TOperation, TCandidate>, IOperator<TOperation, TCandidate>> OtherwiseParameter { get; } =
        new(nameof(Otherwise), static owner => owner.Otherwise, static (owner, value) => owner with { Otherwise = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [TriggerParameter, OtherwiseParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([ChildOperator, Otherwise], invariant);

    public override bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Restores([ChildOperator, Otherwise], invariant);

    public override ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([ChildOperator, Otherwise]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.Wrap<TCandidate, TSearchState, TriggerWrapper>(scope.ResolveOperator(ChildOperator),
            new TriggerWrapper(scope.CreateChildScope().Resolve(Trigger), scope.ResolveOperator(Otherwise)));

    private readonly struct TriggerWrapper(ITriggerExecutor trigger, IExecutor otherwise) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult> =>
            invocation.Proceed(trigger.IsDue() ? null : otherwise);
    }
}

public static class TriggeredOperator
{
    public static TriggeredOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, ITrigger trigger, IOperator<TOperation, TCandidate> otherwise)
        where TOperation : IOperation<TOperation> => new(childOperator, trigger, otherwise);
}

public static class TriggeredOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : IOperation<TOperation>
    {
        /// <summary>Runs a call on this operator when the trigger fires and on another one when it does not.</summary>
        public TriggeredOperator<TOperation, TCandidate> AppliedWhen(ITrigger trigger, IOperator<TOperation, TCandidate> otherwise) => new(source, trigger, otherwise);
    }

    extension<TCandidate>(IOperator<Crossover, TCandidate> crossover)
    {
        /// <summary>Crosses when the trigger fires and otherwise keeps the first parents.</summary>
        public TriggeredOperator<Crossover, TCandidate> AppliedWhen(ITrigger trigger) => new(crossover, trigger, SelectFirstParentCrossover<TCandidate>.Instance);
    }

    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>Mutates when the trigger fires and otherwise keeps the parents.</summary>
        public TriggeredOperator<Mutation, TCandidate> AppliedWhen(ITrigger trigger) => new(mutator, trigger, NoChangeMutator<TCandidate>.Instance);
    }

    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        /// <summary>Refines when the trigger fires and otherwise keeps the candidates.</summary>
        public TriggeredOperator<Refinement, TCandidate> AppliedWhen(ITrigger trigger) => new(refiner, trigger, NoChangeRefiner<TCandidate>.Instance);
    }

    extension<TCandidate, TSearchState>(IOperator<Interception<TSearchState>, TCandidate> interceptor)
        where TSearchState : class, ISearchState
    {
        /// <summary>Transforms the state when the trigger fires and otherwise keeps it.</summary>
        public TriggeredOperator<Interception<TSearchState>, TCandidate> AppliedWhen(ITrigger trigger) => new(interceptor, trigger, new IdentityInterceptor<TCandidate, TSearchState>());
    }

    extension<TCandidate>(IOperator<Termination, TCandidate> terminator)
    {
        /// <summary>Checks the terminator when the trigger fires and otherwise continues.</summary>
        public TriggeredOperator<Termination, TCandidate> AppliedWhen(ITrigger trigger) => new(terminator, trigger, new NeverTerminator<TCandidate>());
    }
}
