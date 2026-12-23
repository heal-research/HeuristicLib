using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

public static class CompositeSearchSpace
{
    extension<T1, TS1, T2, TS2>(TS1 searchSpace1)
        where TS1 : class, ISearchSpace<T1>
        where TS2 : class, ISearchSpace<T2>
    {
        public CompositeSearchSpace<T1, TS1, T2, TS2> CombinedWith(TS2 searchSpace2) => new(searchSpace1, searchSpace2);
    }
}

/// <summary>The search space of <see cref="CompositeCandidate{T1, T2}"/>: each component belongs to the search space of its side.</summary>
/// <remarks>
/// The invariants of both component search spaces are stated as
/// <see cref="ComponentInvariant{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>, so operators on
/// whole candidates are checked against them. Operators placed on a component with
/// <c>On(component)</c> are checked against the component's search space.
/// </remarks>
public record CompositeSearchSpace<T1, TS1, T2, TS2>(TS1 SearchSpace1, TS2 SearchSpace2) : ICompositeSearchSpace<CompositeCandidate<T1, T2>>
    where TS1 : class, ISearchSpace<T1>
    where TS2 : class, ISearchSpace<T2>
{
    public static ICandidateComponent<CompositeCandidate<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>, T1, TS1> Part1 { get; } = new FirstComponent();

    public static ICandidateComponent<CompositeCandidate<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>, T2, TS2> Part2 { get; } = new SecondComponent();

    public bool Contains(CompositeCandidate<T1, T2> candidate) => SearchSpace1.Contains(candidate.Part1) && SearchSpace2.Contains(candidate.Part2);

    public ValueArray<ICandidateInvariant<CompositeCandidate<T1, T2>>> Invariants => [.. Part1.Invariants(this), .. Part2.Invariants(this)];

    public IReadOnlyList<ICandidateComponent<CompositeCandidate<T1, T2>>> Components => [Part1, Part2];

    public CompositeCandidate<T1, T2> Compose(ComponentValues<CompositeCandidate<T1, T2>> components) => new(components.Get(Part1), components.Get(Part2));

    public CompositeCreator<CompositeCandidate<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>> CombineCreators(IOperator<Creation, T1> operator1, IOperator<Creation, T2> operator2)
    {
        return CompositeCreator.Create(operator1.On(Part1), operator2.On(Part2));
    }

    /// <summary>Mutates both components of every candidate.</summary>
    /// <remarks>Mutate one component per candidate with <see cref="ChoosePerItemOperator.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> over <c>mutator.On(component).KeepOthers()</c> for each component instead.</remarks>
    public CompositeMutator<CompositeCandidate<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>> CombineMutators(IOperator<Mutation, T1> operator1, IOperator<Mutation, T2> operator2)
    {
        return CompositeMutator.Create(operator1.On(Part1), operator2.On(Part2));
    }

    public CompositeCrossover<CompositeCandidate<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>> CombineCrossovers(IOperator<Crossover, T1> operator1, IOperator<Crossover, T2> operator2)
    {
        return CompositeCrossover.Create(operator1.On(Part1), operator2.On(Part2));
    }

    internal sealed record FirstComponent : ICandidateComponent<CompositeCandidate<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>, T1, TS1>
    {
        public string Name => nameof(CompositeCandidate<,>.Part1);
        public T1 Get(CompositeCandidate<T1, T2> composite) => composite.Part1;
        public CompositeCandidate<T1, T2> With(CompositeCandidate<T1, T2> composite, T1 component) => composite with { Part1 = component };
        public TS1 SearchSpace(CompositeSearchSpace<T1, TS1, T2, TS2> searchSpace) => searchSpace.SearchSpace1;
    }

    internal sealed record SecondComponent : ICandidateComponent<CompositeCandidate<T1, T2>, CompositeSearchSpace<T1, TS1, T2, TS2>, T2, TS2>
    {
        public string Name => nameof(CompositeCandidate<,>.Part2);
        public T2 Get(CompositeCandidate<T1, T2> composite) => composite.Part2;
        public CompositeCandidate<T1, T2> With(CompositeCandidate<T1, T2> composite, T2 component) => composite with { Part2 = component };
        public TS2 SearchSpace(CompositeSearchSpace<T1, TS1, T2, TS2> searchSpace) => searchSpace.SearchSpace2;
    }
}

/// <summary>The search space of <see cref="CompositeCandidate{T1, T2, T3}"/>: each component belongs to the search space at its position.</summary>
/// <inheritdoc cref="CompositeSearchSpace{T1, TS1, T2, TS2}" path="/remarks"/>
public record CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>(TS1 SearchSpace1, TS2 SearchSpace2, TS3 SearchSpace3) : ICompositeSearchSpace<CompositeCandidate<T1, T2, T3>>
    where TS1 : class, ISearchSpace<T1>
    where TS2 : class, ISearchSpace<T2>
    where TS3 : class, ISearchSpace<T3>
{
    public static ICandidateComponent<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>, T1, TS1> Part1 { get; } = new FirstComponent();

    public static ICandidateComponent<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>, T2, TS2> Part2 { get; } = new SecondComponent();

    public static ICandidateComponent<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>, T3, TS3> Part3 { get; } = new ThirdComponent();

    public bool Contains(CompositeCandidate<T1, T2, T3> candidate)
    {
        return SearchSpace1.Contains(candidate.Part1) && SearchSpace2.Contains(candidate.Part2) && SearchSpace3.Contains(candidate.Part3);
    }

    public ValueArray<ICandidateInvariant<CompositeCandidate<T1, T2, T3>>> Invariants => [.. Part1.Invariants(this), .. Part2.Invariants(this), .. Part3.Invariants(this)];

    public IReadOnlyList<ICandidateComponent<CompositeCandidate<T1, T2, T3>>> Components => [Part1, Part2, Part3];

    public CompositeCandidate<T1, T2, T3> Compose(ComponentValues<CompositeCandidate<T1, T2, T3>> components)
    {
        return new(components.Get(Part1), components.Get(Part2), components.Get(Part3));
    }

    public CompositeCreator<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>> CombineCreators(IOperator<Creation, T1> operator1, IOperator<Creation, T2> operator2, IOperator<Creation, T3> operator3)
    {
        return CompositeCreator.Create(operator1.On(Part1), operator2.On(Part2), operator3.On(Part3));
    }

    /// <summary>Mutates every component of every candidate.</summary>
    /// <remarks>Mutate one component per candidate with <see cref="ChoosePerItemOperator.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> over <c>mutator.On(component).KeepOthers()</c> for each component instead.</remarks>
    public CompositeMutator<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>> CombineMutators(IOperator<Mutation, T1> operator1, IOperator<Mutation, T2> operator2, IOperator<Mutation, T3> operator3)
    {
        return CompositeMutator.Create(operator1.On(Part1), operator2.On(Part2), operator3.On(Part3));
    }

    public CompositeCrossover<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>> CombineCrossovers(IOperator<Crossover, T1> operator1, IOperator<Crossover, T2> operator2, IOperator<Crossover, T3> operator3)
    {
        return CompositeCrossover.Create(operator1.On(Part1), operator2.On(Part2), operator3.On(Part3));
    }

    internal sealed record FirstComponent : ICandidateComponent<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>, T1, TS1>
    {
        public string Name => nameof(CompositeCandidate<,,>.Part1);
        public T1 Get(CompositeCandidate<T1, T2, T3> composite) => composite.Part1;
        public CompositeCandidate<T1, T2, T3> With(CompositeCandidate<T1, T2, T3> composite, T1 component) => composite with { Part1 = component };
        public TS1 SearchSpace(CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3> searchSpace) => searchSpace.SearchSpace1;
    }

    internal sealed record SecondComponent : ICandidateComponent<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>, T2, TS2>
    {
        public string Name => nameof(CompositeCandidate<,,>.Part2);
        public T2 Get(CompositeCandidate<T1, T2, T3> composite) => composite.Part2;
        public CompositeCandidate<T1, T2, T3> With(CompositeCandidate<T1, T2, T3> composite, T2 component) => composite with { Part2 = component };
        public TS2 SearchSpace(CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3> searchSpace) => searchSpace.SearchSpace2;
    }

    internal sealed record ThirdComponent : ICandidateComponent<CompositeCandidate<T1, T2, T3>, CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3>, T3, TS3>
    {
        public string Name => nameof(CompositeCandidate<,,>.Part3);
        public T3 Get(CompositeCandidate<T1, T2, T3> composite) => composite.Part3;
        public CompositeCandidate<T1, T2, T3> With(CompositeCandidate<T1, T2, T3> composite, T3 component) => composite with { Part3 = component };
        public TS3 SearchSpace(CompositeSearchSpace<T1, TS1, T2, TS2, T3, TS3> searchSpace) => searchSpace.SearchSpace3;
    }
}
