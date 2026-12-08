using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>Creates each component with the creator in its slot and assembles candidates with the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Compose"/>.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one slot,
/// which validation checks. Unlike a composite crossover or mutator it cannot leave slots out, because there are no parents
/// the other components could come from.
/// </para>
/// <para>
/// Each creator creates the whole batch from its own random stream, forked by the position of its slot, so two components
/// with equal creators still get independent values.
/// </para>
/// </remarks>
public sealed record CompositeCreator<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentSlot<Creation, TCompositeCandidate, TCompositeSearchSpace>> Slots)
    : Creator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeCreator<TCompositeCandidate, TCompositeSearchSpace>, ComponentSlot<Creation, TCompositeCandidate, TCompositeSearchSpace>> SlotsParameter { get; } =
        new(nameof(Slots), static creator => creator.Slots, static (creator, value) => creator with { Slots = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SlotsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.ValidateSlots(context, Slots, SlotsParameter, "creator", everyComponentNeedsASlot: true);
    }

    protected override ICreationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var resolver = new SlotResolver<TSearchState>(scope);
        return new Executor(scope.SearchSpace, [.. Slots.Select(slot => slot.Accept(resolver))]);
    }

    private sealed class Executor(TCompositeSearchSpace searchSpace, ImmutableArray<ISlotExecutor> slots) : CreationExecutor<TCompositeCandidate>
    {
        // Each creator creates the whole batch, so a creator that spreads its values over a batch still does.
        public override IReadOnlyList<TCompositeCandidate> Create(int count, IRandomNumberGenerator random)
        {
            var created = slots.Select((slot, index) => (slot.Component, Values: slot.Create(count, random.Fork(index)))).ToList();
            return [.. Enumerable.Range(0, count).Select(index => searchSpace.Compose(new ComponentValues<TCompositeCandidate>(created.ToDictionary(slot => slot.Component, slot => slot.Values[index]))))];
        }
    }

    private interface ISlotExecutor
    {
        ICandidateComponent Component { get; }

        IReadOnlyList<object?> Create(int count, IRandomNumberGenerator random);
    }

    private sealed class SlotExecutor<TComponent>(ICandidateComponent component, ICreationExecutor<TComponent> creator) : ISlotExecutor
    {
        public ICandidateComponent Component => component;

        public IReadOnlyList<object?> Create(int count, IRandomNumberGenerator random)
        {
            var created = creator.Create(count, random);
            ComponentExecution.ThrowIfCountDiffers(created.Count, count, $"creator of the component {component.Name}");
            return [.. created.Select(value => (object?)value)];
        }
    }

    private sealed class SlotResolver<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        : IComponentSlotVisitor<Creation, TCompositeCandidate, TCompositeSearchSpace, ISlotExecutor>
        where TSearchState : class, ISearchState
    {
        public ISlotExecutor Visit<TComponent, TComponentSearchSpace>(ComponentSlot<Creation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> slot)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new SlotExecutor<TComponent>(slot.Component, ComponentExecution.Scope(scope, slot.Component).Resolve(slot.Operator));
        }
    }
}

public static class CompositeCreator
{
    /// <summary>Creates every component with the creator in its slot.</summary>
    public static CompositeCreator<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(
        params IReadOnlyList<ComponentSlot<Creation, TCompositeCandidate, TCompositeSearchSpace>> slots)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(slots.ToValueArray());
    }
}
