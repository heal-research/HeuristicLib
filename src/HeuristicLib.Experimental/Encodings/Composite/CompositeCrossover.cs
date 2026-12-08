using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>Crosses each component of composite parents with the crossover in its slot.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one slot,
/// which validation checks. To set only some slots, state which parent the other components come from, as in
/// <c>crossover.On(component).OthersFromFirstParent()</c>. <see cref="OthersCrossover"/> then supplies them, and a slot may
/// also hold a component the search space does not list, such as a component of a component.
/// </para>
/// <para>
/// Every crossover receives its component of the original parents. The order of the slots therefore decides only which
/// random stream each crossover draws from, forked by its position. This holds when the components are independent, as
/// the properties of a record are. When two components overlap, the later slot overwrites what they share.
/// </para>
/// </remarks>
public sealed record CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentSlot<Crossover, TCompositeCandidate, TCompositeSearchSpace>> Slots)
    : Crossover<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    /// <summary>The crossover of whole candidates that supplies every component without a slot, or <see langword="null"/> when every component has one.</summary>
    /// <remarks>It receives the original parents, and the slots then replace their components in its results.</remarks>
    public IOperator<Crossover, TCompositeCandidate>? OthersCrossover { get; init; }

    public static ListParameter<CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace>, ComponentSlot<Crossover, TCompositeCandidate, TCompositeSearchSpace>> SlotsParameter { get; } =
        new(nameof(Slots), static crossover => crossover.Slots, static (crossover, value) => crossover with { Slots = value.ToValueArray() });

    public static Parameter<CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace>, IOperator<Crossover, TCompositeCandidate>?> OthersCrossoverParameter { get; } =
        new(nameof(OthersCrossover), static crossover => crossover.OthersCrossover, static (crossover, value) => crossover with { OthersCrossover = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SlotsParameter, OthersCrossoverParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>Takes every component without a slot from the result of <paramref name="crossover"/>.</summary>
    /// <param name="crossover">A crossover of whole candidates, usually one that works for any type, such as <see cref="SelectFirstParentCrossover{TCandidate}"/>.</param>
    public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> Others(IOperator<Crossover, TCompositeCandidate> crossover) => this with { OthersCrossover = crossover };

    /// <summary>Takes every component without a slot from the first parent.</summary>
    public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> OthersFromFirstParent() => Others(SelectFirstParentCrossover<TCompositeCandidate>.Instance);

    /// <summary>Takes every component without a slot from the second parent.</summary>
    public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> OthersFromSecondParent() => Others(SelectSecondParentCrossover<TCompositeCandidate>.Instance);

    /// <summary>Takes every component without a slot from one parent, chosen at random for each child.</summary>
    /// <remarks>All of them come from the same parent. To choose a parent per component, put a <see cref="RandomCrossover{TCandidate}"/> in the slot of each.</remarks>
    public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> OthersFromRandomParent() => Others(new RandomCrossover<TCompositeCandidate>());

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.ValidateSlots(context, Slots, SlotsParameter, "crossover", everyComponentNeedsASlot: OthersCrossover is null);
    }

    protected override ICrossoverExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var resolver = new SlotResolver<TSearchState>(scope);
        return new Executor([.. Slots.Select(slot => slot.Accept(resolver))], OthersCrossover is null ? null : scope.Resolve(OthersCrossover));
    }

    private sealed class Executor(ImmutableArray<ISlotExecutor> slots, ICrossoverExecutor<TCompositeCandidate>? othersCrossover) : CrossoverExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Cross(IReadOnlyList<Parents<TCompositeCandidate>> parents, IRandomNumberGenerator random)
        {
            // Without an others crossover the slots replace every component, so nothing of the first parents remains.
            var children = othersCrossover?.Cross(parents, random.Fork(slots.Length)) ?? [.. parents.Select(pair => pair.Parent1)];
            ComponentExecution.ThrowIfCountDiffers(children.Count, parents.Count, "crossover of the other components");
            foreach (var (index, slot) in slots.Index())
            {
                children = slot.Cross(parents, children, random.Fork(index));
            }

            return children;
        }
    }

    private interface ISlotExecutor
    {
        /// <summary>Returns <paramref name="children"/> with the slot's component replaced by the crossed one of their parents.</summary>
        IReadOnlyList<TCompositeCandidate> Cross(IReadOnlyList<Parents<TCompositeCandidate>> parents, IReadOnlyList<TCompositeCandidate> children, IRandomNumberGenerator random);
    }

    private sealed class SlotExecutor<TComponent, TComponentSearchSpace>(
        ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component,
        ICrossoverExecutor<TComponent> crossover)
        : ISlotExecutor
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        public IReadOnlyList<TCompositeCandidate> Cross(IReadOnlyList<Parents<TCompositeCandidate>> parents, IReadOnlyList<TCompositeCandidate> children, IRandomNumberGenerator random)
        {
            var crossed = crossover.Cross([.. parents.Select(pair => Parents.From(component.Get(pair.Parent1), component.Get(pair.Parent2)))], random);
            ComponentExecution.ThrowIfCountDiffers(crossed.Count, parents.Count, $"crossover of the component {component.Name}");
            return [.. children.Zip(crossed, component.With)];
        }
    }

    private sealed class SlotResolver<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        : IComponentSlotVisitor<Crossover, TCompositeCandidate, TCompositeSearchSpace, ISlotExecutor>
        where TSearchState : class, ISearchState
    {
        public ISlotExecutor Visit<TComponent, TComponentSearchSpace>(ComponentSlot<Crossover, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> slot)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new SlotExecutor<TComponent, TComponentSearchSpace>(slot.Component, ComponentExecution.Scope(scope, slot.Component).Resolve(slot.Operator));
        }
    }
}

public static class CompositeCrossover
{
    /// <summary>Crosses every component with the crossover in its slot.</summary>
    public static CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(
        params IReadOnlyList<ComponentSlot<Crossover, TCompositeCandidate, TCompositeSearchSpace>> slots)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(slots.ToValueArray());
    }

    extension<TCompositeCandidate, TCompositeSearchSpace>(ComponentSlot<Crossover, TCompositeCandidate, TCompositeSearchSpace> slot)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        /// <summary>Crosses this slot's component and takes the others from the result of <paramref name="crossover"/>.</summary>
        /// <param name="crossover">A crossover of whole candidates, usually one that works for any type, such as <see cref="SelectFirstParentCrossover{TCandidate}"/>.</param>
        public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> Others(IOperator<Crossover, TCompositeCandidate> crossover) => Create(slot).Others(crossover);

        /// <summary>Crosses this slot's component and takes the others from the first parent.</summary>
        public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> OthersFromFirstParent() => Create(slot).OthersFromFirstParent();

        /// <summary>Crosses this slot's component and takes the others from the second parent.</summary>
        public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> OthersFromSecondParent() => Create(slot).OthersFromSecondParent();

        /// <summary>Crosses this slot's component and takes all others from one parent, chosen at random for each child.</summary>
        public CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> OthersFromRandomParent() => Create(slot).OthersFromRandomParent();
    }
}
