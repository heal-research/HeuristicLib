namespace HEAL.HeuristicLib.CompositeCandidates;

/// <summary>One slot of a composite operator: a component and the operator that works on it.</summary>
/// <remarks>
/// <para>
/// Create one with <c>op.On(component)</c> and pass it to a composite operator of its role, such as
/// <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/>. A slot is no operator itself, because its
/// operator says nothing about the other components.
/// </para>
/// <para>
/// Only <see cref="ComponentSlot{TOperation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>
/// derives from this record, so every slot pairs a component with an operator of the component's type. This base lets
/// slots for components of different types share a list. A composite operator of another role reads them with
/// <see cref="Accept{TResult}"/>.
/// </para>
/// </remarks>
public abstract record ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace> : IConfigurationNode
    where TOperation : IOperation<TOperation>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
{
    private protected ComponentSlot()
    {
    }

    /// <summary>Gets the component the slot's operator works on, which compares by value.</summary>
    public abstract ICandidateComponent<TCompositeCandidate> Component { get; }

    public abstract IReadOnlyList<IParameter> GetParameters();

    /// <summary>Calls <paramref name="visitor"/> with this slot and the types of its component.</summary>
    public abstract TResult Accept<TResult>(IComponentSlotVisitor<TOperation, TCompositeCandidate, TCompositeSearchSpace, TResult> visitor);
}

/// <inheritdoc cref="ComponentSlot{TOperation, TCompositeCandidate, TCompositeSearchSpace}" path="/summary"/>
/// <remarks>
/// <para>
/// <see cref="Operator"/> binds to the
/// <see cref="ComponentProblem{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/> of the run's
/// problem, so it sees the component's search space, and validation checks it against that search space.
/// </para>
/// <para>
/// Each executor of a composite operator binds the operators in its slots to component problems of its own. To keep an
/// executor across child scopes, such as the turns of a cycle, share the composite operator. Sharing
/// <see cref="Operator"/> alone has no effect there.
/// </para>
/// </remarks>
public sealed record ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<TOperation, TComponent> Operator)
    : ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace>
    where TOperation : IOperation<TOperation>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public override ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component { get; } = Component;

    public static Parameter<ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>> ComponentParameter { get; } =
        new(nameof(Component), static slot => slot.Component, static (slot, value) => new(value, slot.Operator));

    public static Parameter<ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<TOperation, TComponent>> OperatorParameter { get; } =
        new(nameof(Operator), static slot => slot.Operator, static (slot, value) => slot with { Operator = value })
        {
            ChildExecution = ComponentExecution.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>,
            ChildSearchSpace = static (slot, searchSpace) => ComponentExecution.ChildSearchSpace(slot.Component, searchSpace)
        };

    public override IReadOnlyList<IParameter> GetParameters() => [ComponentParameter, OperatorParameter];

    public override TResult Accept<TResult>(IComponentSlotVisitor<TOperation, TCompositeCandidate, TCompositeSearchSpace, TResult> visitor) => visitor.Visit(this);
}

/// <summary>Reads the slots of a composite operator with the types of their components.</summary>
/// <remarks>
/// Only the author of a composite operator for another role implements it, to resolve the operator of each slot with
/// <see cref="ComponentExecution.Scope{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace, TSearchState}"/>.
/// </remarks>
public interface IComponentSlotVisitor<TOperation, TCompositeCandidate, TCompositeSearchSpace, out TResult>
    where TOperation : IOperation<TOperation>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
{
    TResult Visit<TComponent, TComponentSearchSpace>(ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> slot)
        where TComponentSearchSpace : class, ISearchSpace<TComponent>;
}
