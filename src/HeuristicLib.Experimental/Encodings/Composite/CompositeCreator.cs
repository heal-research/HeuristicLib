using System.Collections;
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
        return new Executor(scope.SearchSpace, [.. Slots.Select(slot => (slot.Component, slot.Accept(resolver)))]);
    }

    /// <summary>Creates the values of one component for a batch of candidates, as a list of the component's type.</summary>
    private delegate IEnumerable CreateSlot(int count, IRandomNumberGenerator random);

    private sealed class Executor(TCompositeSearchSpace searchSpace, ImmutableArray<(ICandidateComponent<TCompositeCandidate> Component, CreateSlot Create)> slots) : CreationExecutor<TCompositeCandidate>
    {
        // Each creator creates the whole batch, so a creator that spreads its values over a batch still does.
        public override IReadOnlyList<TCompositeCandidate> Create(int count, IRandomNumberGenerator random)
        {
            var created = slots.Index().ToDictionary(slot => slot.Item.Component, slot => slot.Item.Create(count, random.Fork(slot.Index)));
            return [.. Enumerable.Range(0, count).Select(index => searchSpace.Compose(new ComponentValues<TCompositeCandidate>(created, index)))];
        }
    }

    private sealed class SlotResolver<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        : IComponentSlotVisitor<Creation, TCompositeCandidate, TCompositeSearchSpace, CreateSlot>
        where TSearchState : class, ISearchState
    {
        public CreateSlot Visit<TComponent, TComponentSearchSpace>(ComponentSlot<Creation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> slot)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            var creator = ComponentExecution.Scope(scope, slot.Component).Resolve(slot.Operator);
            return (count, random) =>
            {
                var created = creator.Create(count, random);
                ComponentExecution.ThrowIfCountDiffers(created.Count, count, $"creator of the component {slot.Component.Name}");
                return created;
            };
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

/// <summary>The created components of one candidate, read by component.</summary>
public readonly struct ComponentValues<TCompositeCandidate>
{
    private readonly IReadOnlyDictionary<ICandidateComponent<TCompositeCandidate>, IEnumerable> created;
    private readonly int index;

    /// <summary>Holds the components of the candidate at <paramref name="index"/> of a created batch.</summary>
    /// <remarks>Only a creator that calls <see cref="ICompositeSearchSpace{TCompositeCandidate}.Compose"/> itself needs it.</remarks>
    /// <param name="created">The values of each component for the whole batch, as an <see cref="IReadOnlyList{T}"/> of the component's type.</param>
    /// <param name="index">The position of the candidate in each of these lists.</param>
    public ComponentValues(IReadOnlyDictionary<ICandidateComponent<TCompositeCandidate>, IEnumerable> created, int index)
    {
        this.created = created;
        this.index = index;
    }

    /// <exception cref="InvalidOperationException">There are no created values of <paramref name="component"/>.</exception>
    public TComponent Get<TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        if (!created.TryGetValue(component, out var values))
        {
            throw new InvalidOperationException($"There are no created values of the component {component.Name}.");
        }

        // A dictionary cannot state that the values of each component are a list of the component's type.
        return ((IReadOnlyList<TComponent>)values)[index];
    }
}
