using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A mutator of one component of composite candidates, as a part of a <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// Create one with <see cref="ComponentOperatorExtensions"/>: <c>mutator.On(component)</c> returns a
/// <see cref="ComponentMutator{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>.
/// <typeparamref name="TCompositeSearchSpace"/> is the search space the component belongs to, so the mutators of one
/// <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/> are of components of one search space.
/// </remarks>
#pragma warning disable S2326 // The search space type parameter only ties component mutators to one composite search space.
public interface IComponentMutator<TCompositeCandidate, TCompositeSearchSpace> : IOperator<Mutation, TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
#pragma warning restore S2326
{
    /// <summary>Gets the component this mutator mutates, which compares by value.</summary>
    ICandidateComponent Component { get; }
}

/// <summary>Mutates every component of composite candidates with the mutator of that component.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one
/// mutator, which is checked when the executor is built. Leave a component unchanged with
/// <see cref="NoChangeMutator{TCandidate}"/> on it, and mutate one component alone with its component mutator.
/// </para>
/// <para>
/// It mutates with the component mutators in turn, each drawing from its own random stream, as a
/// <see cref="PipelineMutator{TCandidate}"/> of them does. Mutate
/// one randomly chosen component per candidate with
/// <see cref="ChoosePerItem.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> over the
/// component mutators instead. Validation checks each component's mutator against the component's search space.
/// </para>
/// </remarks>
public sealed record CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> ComponentMutators)
    : Mutator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>, IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> ComponentMutatorsParameter { get; } =
        new(nameof(ComponentMutators), static mutator => mutator.ComponentMutators, static (mutator, value) => mutator with { ComponentMutators = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentMutatorsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <exception cref="InvalidOperationException">
    /// A component of the search space has no mutator or more than one, or a mutator mutates a component the search space
    /// does not compose.
    /// </exception>
    protected override IMutationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ComponentOperation.ThrowIfComponentsAreNotCoveredOnce([.. ComponentMutators.Select(componentMutator => componentMutator.Component)], scope.SearchSpace.Components, "mutator");
        ImmutableArray<IMutationExecutor<TCompositeCandidate>> componentMutators = [.. ComponentMutators.Select(componentMutator => scope.Resolve(componentMutator))];
        return new Executor(componentMutators);
    }

    private sealed class Executor(ImmutableArray<IMutationExecutor<TCompositeCandidate>> componentMutators)
        : MutationExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IRandomNumberGenerator random)
        {
            var mutated = parents;
            foreach (var (componentMutator, index) in componentMutators.Select((componentMutator, index) => (componentMutator, index)))
            {
                mutated = componentMutator.Mutate(mutated, random.Fork(index));
            }

            return mutated;
        }
    }
}

public static class CompositeMutator
{
    public static CompositeMutator<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(
        params IReadOnlyList<IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> componentMutators)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentMutators.ToValueArray());
    }
}
