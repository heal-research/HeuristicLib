using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

public static class CompositeSearchSpace
{
    public static CompositeSearchSpace<T1, TS1, T2, TS2> CombinedWith<T1, TS1, T2, TS2>(this TS1 enc1, TS2 enc2)
        where TS1 : class, ISearchSpace<T1>
        where TS2 : class, ISearchSpace<T2>
    {
        return new(enc1, enc2);
    }
}

/// <summary>The search space of <see cref="CompositeGenotype{T1, T2}"/>: each component belongs to the search space of its side.</summary>
/// <remarks>
/// The invariants of both component search spaces are stated as
/// <see cref="ComponentInvariant{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>, so operators on
/// whole candidates are checked against them. Operators lifted to a component with
/// <see cref="ComponentOperatorExtensions"/> are checked against the component's search space.
/// </remarks>
public record CompositeSearchSpace<T1, TS1, T2, TS2>(TS1 SearchSpace, TS2 SearchSpace2) : ICompositeSearchSpace<CompositeGenotype<T1, T2>>
    where TS1 : class, ISearchSpace<T1>
    where TS2 : class, ISearchSpace<T2>
{
    public static FirstComponent Part1 => new();

    public static SecondComponent Part2 => new();

    public bool Contains(CompositeGenotype<T1, T2> candidate) => SearchSpace.Contains(candidate.Part1) && SearchSpace2.Contains(candidate.Part2);

    public ValueArray<ICandidateInvariant<CompositeGenotype<T1, T2>>> Invariants => [.. Part1.Invariants(this), .. Part2.Invariants(this)];

    public IReadOnlyList<object> Components => [Part1, Part2];

    public CompositeGenotype<T1, T2> Compose(ComponentValues<CompositeGenotype<T1, T2>> components) => new(components.Get(Part1), components.Get(Part2));

    public ComponentwiseCreator<CompositeGenotype<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>> CombineCreators(IOperator<Creation, T1> operator1, IOperator<Creation, T2> operator2)
    {
        return ComponentwiseCreator.Create(operator1.On(Part1), operator2.On(Part2));
    }

    /// <summary>Mutates both components of every candidate.</summary>
    /// <remarks>Mutate one component per candidate with <see cref="ChoosePerItem.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> over the component mutators instead.</remarks>
    public PipelineMutator<CompositeGenotype<T1, T2>> CombineMutator(IOperator<Mutation, T1> operator1, IOperator<Mutation, T2> operator2)
    {
        return PipelineMutator.Create(operator1.On(Part1), operator2.On(Part2));
    }

    public ComponentwiseCrossover<CompositeGenotype<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>> CombineCrossover(IOperator<Crossover, T1> operator1, IOperator<Crossover, T2> operator2)
    {
        return ComponentwiseCrossover.Create(operator1.On(Part1), operator2.On(Part2));
    }

    public sealed record FirstComponent : ICandidateComponent<CompositeGenotype<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>, T1, TS1>
    {
        public string Name => nameof(CompositeGenotype<,>.Part1);
        public T1 Get(CompositeGenotype<T1, T2> composite) => composite.Part1;
        public CompositeGenotype<T1, T2> With(CompositeGenotype<T1, T2> composite, T1 component) => composite with { Part1 = component };
        public TS1 SearchSpace(CompositeSearchSpace<T1, TS1, T2, TS2> searchSpace) => searchSpace.SearchSpace;
    }

    public sealed record SecondComponent : ICandidateComponent<CompositeGenotype<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>, T2, TS2>
    {
        public string Name => nameof(CompositeGenotype<,>.Part2);
        public T2 Get(CompositeGenotype<T1, T2> composite) => composite.Part2;
        public CompositeGenotype<T1, T2> With(CompositeGenotype<T1, T2> composite, T2 component) => composite with { Part2 = component };
        public TS2 SearchSpace(CompositeSearchSpace<T1, TS1, T2, TS2> searchSpace) => searchSpace.SearchSpace2;
    }
}
