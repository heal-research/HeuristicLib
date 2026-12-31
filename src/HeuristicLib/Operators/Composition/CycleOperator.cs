using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Runs each call on one child, taking turns in child order and starting over after the last.</summary>
/// <remarks>
/// The trigger is checked before every call but the first, and the next child takes over whenever it fires. By default it
/// fires on every check, so the turns change with every call. An interval of n gives each child n calls in a row. The turn
/// belongs to the executor, so it restarts in a new scope. The trigger starts with the first call, so changes of a clock
/// before that call do not end the first turn.
/// </remarks>
[Configuration("CycleOperator")]
public sealed record CycleOperator<TOperation, TCandidate> : MultiOperator<TOperation, TCandidate>
    where TOperation : IOperation<TOperation>
{
    public CycleOperator(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators) : base(childOperators)
    {
    }

    /// <summary>Decides when the next child takes over.</summary>
    public ITrigger Trigger { get; init; } = new EveryNthIterationTrigger(1);

    public static Parameter<CycleOperator<TOperation, TCandidate>, ITrigger> TriggerParameter { get; } =
        new(nameof(Trigger), static owner => owner.Trigger, static (owner, value) => owner with { Trigger = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [TriggerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(ChildOperators.Count > 0, ChildOperatorsParameter, "must not be empty");
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        ImmutableArray<IExecutor> children = [.. ChildOperators.Select(child => scope.ResolveOperator(child))];
        var triggerScope = scope.CreateChildScope();
        var turns = new Turns(children, () => triggerScope.Resolve(Trigger));
        return TOperation.Wrap<TCandidate, TSearchState, CycleWrapper>(children[0], new CycleWrapper(turns));
    }

    private sealed class Turns(ImmutableArray<IExecutor> children, Func<ITriggerExecutor> startTrigger)
    {
        private ITriggerExecutor? trigger;
        private int current;

        public IExecutor Next()
        {
            if (trigger is null)
                trigger = startTrigger();
            else if (trigger.IsDue())
                current = (current + 1) % children.Length;
            return children[current];
        }
    }

    private readonly struct CycleWrapper(Turns turns) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult> =>
            invocation.Proceed(turns.Next());
    }
}

public static class CycleOperator
{
    public static CycleOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(params IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators)
        where TOperation : IOperation<TOperation> => new(childOperators);

    public static CycleOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators, ITrigger trigger)
        where TOperation : IOperation<TOperation> => new(childOperators) { Trigger = trigger };
}

public static class CycleOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : IOperation<TOperation>
    {
        /// <summary>Takes turns with other operators, changing with every call. On a cycle they are added to its list and it keeps its trigger.</summary>
        /// <remarks>
        /// The result is a new cycle that holds the operators and not the cycle it was called on. Use
        /// <see cref="CycleOperator.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> to let a
        /// cycle take one turn of another.
        /// </remarks>
        public CycleOperator<TOperation, TCandidate> CycleWith(params IReadOnlyList<IOperator<TOperation, TCandidate>> followingOperators) =>
            source is CycleOperator<TOperation, TCandidate> cycle
                ? cycle with { ChildOperators = [.. cycle.ChildOperators, .. followingOperators] }
                : new([source, .. followingOperators]);

        /// <summary>Takes turns with another operator, changing whenever the trigger fires.</summary>
        public CycleOperator<TOperation, TCandidate> CycleWith(IOperator<TOperation, TCandidate> followingOperator, ITrigger trigger) =>
            CycleOperator.Create([source, followingOperator], trigger);

        /// <summary>Takes turns with other operators, changing whenever the trigger fires.</summary>
        public CycleOperator<TOperation, TCandidate> CycleWith(IReadOnlyList<IOperator<TOperation, TCandidate>> followingOperators, ITrigger trigger) =>
            CycleOperator.Create([source, .. followingOperators], trigger);
    }
}
