using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>Mutates each component of composite candidates with the mutator in its slot.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one slot,
/// which validation checks. To set only some slots, state what happens to the other components, as in
/// <c>mutator.On(component).KeepOthers()</c>. <see cref="OthersMutator"/> then supplies them, and a slot may also hold a
/// component the search space does not list, such as a component of a component.
/// </para>
/// <para>
/// Every mutator receives its component of the original parents, unlike in a <see cref="PipelineMutator{TCandidate}"/>,
/// where each mutator continues with the result of the one before. The order of the slots therefore decides only which
/// random stream each mutator draws from, forked by its position. This holds when the components are independent, as the
/// properties of a record are. When two components overlap, the later slot overwrites what they share.
/// </para>
/// <para>
/// Mutate one randomly chosen component per candidate with
/// <see cref="ChoosePerItem.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> over one
/// composite mutator per component, each of which keeps the others.
/// </para>
/// </remarks>
public sealed record CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentSlot<Mutation, TCompositeCandidate, TCompositeSearchSpace>> Slots)
    : Mutator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    /// <summary>The mutator of whole candidates that supplies every component without a slot, or <see langword="null"/> when every component has one.</summary>
    /// <remarks>It receives the original parents, and the slots then replace their components in its results.</remarks>
    public IOperator<Mutation, TCompositeCandidate>? OthersMutator { get; init; }

    public static ListParameter<CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>, ComponentSlot<Mutation, TCompositeCandidate, TCompositeSearchSpace>> SlotsParameter { get; } =
        new(nameof(Slots), static mutator => mutator.Slots, static (mutator, value) => mutator with { Slots = value.ToValueArray() });

    public static Parameter<CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>, IOperator<Mutation, TCompositeCandidate>?> OthersMutatorParameter { get; } =
        new(nameof(OthersMutator), static mutator => mutator.OthersMutator, static (mutator, value) => mutator with { OthersMutator = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SlotsParameter, OthersMutatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>Takes every component without a slot from the result of <paramref name="mutator"/>.</summary>
    /// <param name="mutator">A mutator of whole candidates, usually one that works for any type, such as <see cref="NoChangeMutator{TCandidate}"/>.</param>
    public CompositeMutator<TCompositeCandidate, TCompositeSearchSpace> Others(IOperator<Mutation, TCompositeCandidate> mutator) => this with { OthersMutator = mutator };

    /// <summary>Leaves every component without a slot unchanged.</summary>
    public CompositeMutator<TCompositeCandidate, TCompositeSearchSpace> KeepOthers() => Others(NoChangeMutator<TCompositeCandidate>.Instance);

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.ValidateSlots(context, Slots, SlotsParameter, "mutator", everyComponentNeedsASlot: OthersMutator is null);
    }

    protected override IMutationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var resolver = new SlotResolver<TSearchState>(scope);
        return new Executor([.. Slots.Select(slot => slot.Accept(resolver))], OthersMutator is null ? null : scope.Resolve(OthersMutator));
    }

    private sealed class Executor(ImmutableArray<ISlotExecutor> slots, IMutationExecutor<TCompositeCandidate>? othersMutator) : MutationExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IRandomNumberGenerator random)
        {
            // Without an others mutator the slots replace every component, so nothing of the parents remains.
            var children = othersMutator?.Mutate(parents, random.Fork(slots.Length)) ?? parents;
            ComponentExecution.ThrowIfCountDiffers(children.Count, parents.Count, "mutator of the other components");
            foreach (var (index, slot) in slots.Index())
            {
                children = slot.Mutate(parents, children, random.Fork(index));
            }

            return children;
        }
    }

    private interface ISlotExecutor
    {
        /// <summary>Returns <paramref name="children"/> with the slot's component replaced by the mutated one of their parents.</summary>
        IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IReadOnlyList<TCompositeCandidate> children, IRandomNumberGenerator random);
    }

    private sealed class SlotExecutor<TComponent, TComponentSearchSpace>(
        ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component,
        IMutationExecutor<TComponent> mutator)
        : ISlotExecutor
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        public IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IReadOnlyList<TCompositeCandidate> children, IRandomNumberGenerator random)
        {
            var mutated = mutator.Mutate([.. parents.Select(component.Get)], random);
            ComponentExecution.ThrowIfCountDiffers(mutated.Count, parents.Count, $"mutator of the component {component.Name}");
            return [.. children.Zip(mutated, component.With)];
        }
    }

    private sealed class SlotResolver<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        : IComponentSlotVisitor<Mutation, TCompositeCandidate, TCompositeSearchSpace, ISlotExecutor>
        where TSearchState : class, ISearchState
    {
        public ISlotExecutor Visit<TComponent, TComponentSearchSpace>(ComponentSlot<Mutation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> slot)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new SlotExecutor<TComponent, TComponentSearchSpace>(slot.Component, ComponentExecution.Scope(scope, slot.Component).Resolve(slot.Operator));
        }
    }
}

public static class CompositeMutator
{
    /// <summary>Mutates every component with the mutator in its slot.</summary>
    public static CompositeMutator<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(
        params IReadOnlyList<ComponentSlot<Mutation, TCompositeCandidate, TCompositeSearchSpace>> slots)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(slots.ToValueArray());
    }

    extension<TCompositeCandidate, TCompositeSearchSpace>(ComponentSlot<Mutation, TCompositeCandidate, TCompositeSearchSpace> slot)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        /// <summary>Mutates this slot's component and takes the others from the result of <paramref name="mutator"/>.</summary>
        /// <param name="mutator">A mutator of whole candidates, usually one that works for any type, such as <see cref="NoChangeMutator{TCandidate}"/>.</param>
        public CompositeMutator<TCompositeCandidate, TCompositeSearchSpace> Others(IOperator<Mutation, TCompositeCandidate> mutator) => Create(slot).Others(mutator);

        /// <summary>Mutates this slot's component and leaves the others unchanged.</summary>
        public CompositeMutator<TCompositeCandidate, TCompositeSearchSpace> KeepOthers() => Create(slot).KeepOthers();
    }
}
