using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using static HEAL.HeuristicLib.Configuration.GenericBinding;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Open generic types match exactly, and closed types by CLR assignability as far as the slot is known.
// Reflection here inspects the open CLR signatures that a generator would see in source.
// No assembly scanning, configuration construction or implicit choice between alternatives.
public sealed class GenericBindingTests
{
    [Fact]
    public void TheProblemDeterminesTheCandidateAndTheAlgorithmDeterminesTheSearchState()
    {
        var ga = Bind(typeof(GeneticAlgorithm<>), typeof(IAlgorithm<RealVector>));
        ga.ShouldBe(typeof(GeneticAlgorithm<RealVector>));
        var interceptor = GeneticAlgorithm<RealVector>.InterceptorParameter.ValueType;
        Bind(typeof(IdentityInterceptor<,>), interceptor).ShouldBe(typeof(IdentityInterceptor<RealVector, PopulationState<RealVector>>));
    }

    [Fact]
    public void TheSameWrapperCanBeValidForOneOperationAndInvalidForAnother()
    {
        var mutation = GeneticAlgorithm<RealVector>.MutatorParameter.ValueType;
        var selection = GeneticAlgorithm<RealVector>.SelectorParameter.ValueType;

        Bind(typeof(ChoosePerItemOperator<,>), mutation).ShouldBe(typeof(ChoosePerItemOperator<Mutation, RealVector>));
        var chooser = typeof(ChoosePerItemOperator<,>);
        var (type, rejection) = Close(chooser, Infer(chooser, selection));
        type.ShouldBeNull();
        rejection.ShouldNotBeNull();
        Should.Throw<InvalidOperationException>(() => Bind(typeof(TournamentSelector<>), mutation));
    }

    // A closed type must fit an open slot whenever one closing argument makes it assignable, and only then. The last column
    // is that argument, or one that shows the misfit.
    public static TheoryData<Type, Type, bool, Type> OpenSlots
    {
        get
        {
            var open = typeof(List<>).GetGenericArguments()[0];
            var sequence = typeof(IEnumerable<>).MakeGenericType(open);
            return new()
            {
                { typeof(List<int[]>), typeof(IList<>).MakeGenericType(open.MakeArrayType()), true, typeof(int) },
                { typeof(List<int[]>), typeof(IList<>).MakeGenericType(open.MakeArrayType(2)), false, typeof(int) },
                { typeof(List<int[,]>), typeof(IList<>).MakeGenericType(open.MakeArrayType(2)), true, typeof(int) },
                { typeof(List<string>), typeof(IEnumerable<>).MakeGenericType(sequence), true, typeof(char) },
                { typeof(List<string>), typeof(IList<>).MakeGenericType(sequence), false, typeof(char) },
                { typeof(List<string>), typeof(IEnumerable<>).MakeGenericType(typeof(List<>).MakeGenericType(open)), false, typeof(char) },
                { typeof(List<string[]>), typeof(IEnumerable<>).MakeGenericType(sequence.MakeArrayType()), true, typeof(char) },
                // A value type does not vary.
                { typeof(List<int>), typeof(IEnumerable<>).MakeGenericType(typeof(IComparable<>).MakeGenericType(open)), false, typeof(int) },
                { typeof(Comparer<object>), typeof(IComparer<>).MakeGenericType(sequence), true, typeof(int) },
                { typeof(Comparer<IEnumerable<int>>), typeof(IComparer<>).MakeGenericType(typeof(List<>).MakeGenericType(open)), true, typeof(int) },
                { typeof(Comparer<string>), typeof(IComparer<>).MakeGenericType(sequence), false, typeof(char) },
                // The slot already knows the arguments that vary.
                { typeof(Func<object, int, string>), typeof(Func<,,>).MakeGenericType(typeof(string), open, typeof(object)), true, typeof(int) },
                { typeof(Func<string, int, object>), typeof(Func<,,>).MakeGenericType(typeof(object), open, typeof(string)), false, typeof(int) }
            };
        }
    }

    [Theory]
    [MemberData(nameof(OpenSlots), DisableDiscoveryEnumeration = true)]
    public void AClosedTypeFitsAnOpenSlotThatOneArgumentMakesAssignable(Type type, Type slot, bool fits, Type argument)
    {
        Substitute(slot, typeof(List<>), [argument]).IsAssignableFrom(type).ShouldBe(fits);

        Fits(type, slot).ShouldBe(fits);
    }

    [Fact]
    public void TwoPartialArrayBindingsCompleteEachOther()
    {
        var open = typeof(List<>).GetGenericArguments()[0];
        var slot = typeof(IPairOf<,>).MakeGenericType(open.MakeArrayType(), typeof(int[]));

        Matches(typeof(Twin<>), slot).ShouldHaveSingleItem().ShouldBe([typeof(int[])]);
        Matches(typeof(Twin<>), typeof(IPairOf<,>).MakeGenericType(open.MakeArrayType(2), typeof(int[]))).ShouldBeEmpty();
    }

    private interface IPairOf<TFirst, TSecond>
    {
        (Type, Type) Types => (typeof(TFirst), typeof(TSecond));
    }

    private sealed class Twin<T> : IPairOf<T, T>;

    [Fact]
    public void TheCacheStaysOpenUntilTheSelectedStrategyDeterminesItsKeyType()
    {
        var slot = GeneticAlgorithm<RealVector>.EvaluatorParameter.ValueType;
        var cache = typeof(CachingEvaluator<,>);

        var partial = Infer(cache, slot);
        partial[0].ShouldBe(typeof(RealVector));
        partial[1].IsGenericParameter.ShouldBeTrue();

        var selector = cache.GetProperty(nameof(CachingEvaluator<,>.KeySelector))!.PropertyType;
        Bind(cache, slot, (selector, typeof(ICacheKeySelector<RealVector, int>))).ShouldBe(typeof(CachingEvaluator<RealVector, int>));
        Should.Throw<InvalidOperationException>(() => Bind(cache, slot, (selector, typeof(ICacheKeySelector<string, int>))));
    }

    [Fact]
    public void TheSlotCannotChooseBetweenTwoObservableBehaviors()
    {
        var slot = typeof(IAlgorithm<RealVector, PopulationState<RealVector>>);
        var counted = typeof(CountedAlgorithm<,,>);
        var observation = Infer(counted, slot)[2];

        observation.IsGenericParameter.ShouldBeTrue();
        var calls = typeof(AlgorithmCallObservation<RealVector, PopulationState<RealVector>>);
        var iterations = typeof(AlgorithmObservation<RealVector, PopulationState<RealVector>>);
        Bind(counted, slot, (observation, calls)).ShouldNotBe(Bind(counted, slot, (observation, iterations)));
    }

    [Fact]
    public void AConcreteMutatorMustFitTheSlot()
    {
        Bind(typeof(UniformMutator), GeneticAlgorithm<RealVector>.MutatorParameter.ValueType).ShouldBe(typeof(UniformMutator));
        Should.Throw<InvalidOperationException>(() => Bind(typeof(UniformMutator), GeneticAlgorithm<RealVector>.SelectorParameter.ValueType));
    }

    [Fact]
    public void AConfigurationNodeSlotLeavesTheCandidateForAnExplicitInput()
    {
        var algorithm = typeof(GeneticAlgorithm<>);
        var slot = typeof(IConfigurationNode);
        var candidate = algorithm.GetGenericArguments().Single();

        Infer(algorithm, slot).Single().ShouldBe(candidate);
        Bind(algorithm, slot).ShouldBe(algorithm);
        Bind(algorithm, slot, (candidate, typeof(RealVector))).ShouldBe(typeof(GeneticAlgorithm<RealVector>));
    }

    [Fact]
    public void TheChildSuppliesTheSearchStateButTheObservationStillNeedsAChoice()
    {
        var counted = typeof(CountedAlgorithm<,,>);
        var slot = typeof(IAlgorithm<RealVector>);
        var child = counted.GetProperty(nameof(WrappingAlgorithm<,>.ChildAlgorithm))!.PropertyType;
        var input = (child, typeof(GeneticAlgorithm<RealVector>));
        var observation = Infer(counted, slot, input)[2];

        observation.IsGenericParameter.ShouldBeTrue();
        Bind(counted, slot, input).ShouldBe(counted);
        Bind(counted, slot, input, (observation, typeof(AlgorithmCallObservation<RealVector, PopulationState<RealVector>>)))
            .ShouldBe(typeof(CountedAlgorithm<RealVector, PopulationState<RealVector>, AlgorithmCallObservation<RealVector, PopulationState<RealVector>>>));
    }

    // fit: CLR assignability of a closed configuration to a closed slot. Out widens reference-type arguments only.
    [Theory]
    [InlineData(typeof(CovariantScale), typeof(IConfigurationNode<IAdaptation>), true)] // library contract
    [InlineData(typeof(TextVariant), typeof(IVariant<object>), true)] // consumer contract
    [InlineData(typeof(InvariantScale), typeof(IInvariantAdaptation<IAdaptation>), false)] // invariant parameter
    [InlineData(typeof(BroadAdaptation), typeof(IConfigurationNode<AdaptedScale>), false)] // narrowing direction
    [InlineData(typeof(NumberVariant), typeof(IVariant<object>), false)] // value-type argument, although object accepts int
    public void AClosedConfigurationFitsAClosedSlotByAssignability(Type configuration, Type slot, bool fits)
    {
        Matches(configuration, slot).Count.ShouldBe(fits ? 1 : 0);
    }

    [Fact]
    public void OpenInferenceBindsTheArgumentOfACovariantSlotExactly()
    {
        Infer(typeof(GenericVariant<>), typeof(IVariant<object>)).ShouldBe([typeof(object)]);
    }

    [Fact]
    public void MultipleStructuralMatchesRequireAnExplicitChoice()
    {
        var configuration = typeof(Alternatives<>);
        var slot = typeof(IChoice<List<int>>);
        Should.Throw<InvalidOperationException>(() => Bind(configuration, slot)).Message.ShouldContain("Ambiguous");

        var item = configuration.GetGenericArguments().Single();
        Bind(configuration, slot, (item, typeof(int))).ShouldBe(typeof(Alternatives<int>));
    }

    // Close the configuration with the arguments that the slot and the inputs determine. It stays open while one is missing.
    private static Type Bind(Type configuration, Type slot, params (Type Pattern, Type Actual)[] inputs)
    {
        return Close(configuration, Infer(configuration, slot, inputs)).Type.ShouldNotBeNull();
    }

    private static Type[] Infer(Type configuration, Type slot, params (Type Pattern, Type Actual)[] inputs)
    {
        var matches = Matches(configuration, slot);
        if (matches.Count == 0)
            throw new InvalidOperationException($"{configuration} is incompatible with slot {slot}.");
        foreach (var (pattern, actual) in inputs)
        {
            matches = Refine(configuration, matches, pattern, actual);
            if (matches.Count == 0)
                throw new InvalidOperationException($"{actual} conflicts with {pattern} for {configuration} in {slot}.");
        }
        var (arguments, ambiguous) = Summarize(configuration, matches);
        return ambiguous
            ? throw new InvalidOperationException($"Ambiguous binding for {configuration} in {slot}. Multiple contracts match.")
            : arguments;
    }

    private interface IChoice<T>
    {
        Type ItemType => typeof(T);
    }

    private sealed class Alternatives<T> : IChoice<T>, IChoice<List<T>>;
}
