using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

/// <summary>Describe a catalog entry's inputs without constructing it and refine its generic arguments.</summary>
public sealed class ConfigurationDescriptionTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly Type MutatorSlot = GeneticAlgorithm<RealVector>.MutatorParameter.ValueType;

    // Only the inputs the algorithm requires.
    private static ConfigurationDefinition Algorithm => new("GeneticAlgorithm",
    [
        ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
        ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
        ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)]))
    ]);

    [Fact]
    public void AnOpenDescriptionNamesTheInputsWithoutExecutableDeclarations()
    {
        var open = Catalog.Describe("GeneticAlgorithm");
        var bound = open.Bind<IAlgorithm<RealVector>>();

        open.ConfigurationType.ShouldBe(typeof(GeneticAlgorithm<>));
        open.IsBound.ShouldBeFalse();
        open.TypeArguments.ShouldBe<Type>(typeof(GeneticAlgorithm<>).GetGenericArguments());
        open.Parameters.Keys.ShouldBe<string>(bound.Parameters.Keys, ignoreOrder: true);
        open.Parameters.Values.ShouldAllBe(parameter => parameter.Parameter == null);
        open.Parameters["Creator"].ValueType.ContainsGenericParameters.ShouldBeTrue();
    }

    [Fact]
    public void ABoundDescriptionMatchesTheAlgorithmBuiltFromItsRequiredInputs()
    {
        var ga = Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>();
        var creator = ga.Parameters["Creator"];
        var populationSize = ga.Parameters["PopulationSize"];
        var generations = ga.Parameters["MaximumGenerations"];

        ga.ConfigurationType.ShouldBe(typeof(GeneticAlgorithm<RealVector>));
        ga.IsBound.ShouldBeTrue();
        ga.TypeArguments.ShouldBe<Type>([typeof(RealVector)]);
        creator.Parameter.ShouldBeSameAs(GeneticAlgorithm<RealVector>.CreatorParameter);
        creator.ValueType.ShouldBe(typeof(IOperator<Creation, RealVector>));
        (creator.IsRequired, creator.IsNullable).ShouldBe((true, false));
        // A property initializer is only known by constructing the algorithm.
        (populationSize.IsRequired, populationSize.HasKnownDefault, populationSize.DefaultValue).ShouldBe((false, false, null));
        (generations.IsRequired, generations.IsNullable).ShouldBe((false, true));

        var required = ga.Parameters.Values.Where(p => p.IsRequired).Select(p => p.Name);
        required.ShouldBe<string>(["Creator", "Crossover", "Mutator"], ignoreOrder: true);
        var document = new ConfigurationDocument(Algorithm).WithParameterValue("MaximumGenerations", Value.Null);
        var built = Catalog.Build<IAlgorithm<RealVector>>(document).ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        built.MaximumGenerations.ShouldBeNull();
        built.GetParameters().ShouldBe<IParameter>(ga.Parameters.Values.Select(p => p.Parameter!), ignoreOrder: true);
    }

    [Fact]
    public void AWrapperDescribesItsInheritedChildAndItsDeclaredDefault()
    {
        var counted = Catalog.Describe("Counted").Bind(MutatorSlot);
        var child = counted.Parameters["ChildOperator"];
        var metric = counted.Parameters["Metric"];

        counted.ConfigurationType.ShouldBe(typeof(CountedOperator<Mutation, RealVector>));
        child.Parameter.ShouldBeSameAs(WrappingOperator<Mutation, RealVector>.ChildOperatorParameter);
        child.ConstructorArgument.ShouldNotBeNull().Name.ShouldBe("childOperator");
        child.IsRequired.ShouldBeTrue();
        (metric.IsRequired, metric.HasKnownDefault).ShouldBe((false, true));
        metric.DefaultValue.ShouldBe(OperatorCountMetric.Invocations);

        // A document without the metric builds with the described default.
        var draft = new ConfigurationDefinition("Counted",
            [("ChildOperator", Algorithm.Parameters["Mutator"]), ("Counter", new ConfigurationDefinition("Counter"))]);
        var built = Catalog.Build<IOperator<Mutation, RealVector>>(new ConfigurationDocument(draft));
        built.ShouldBeOfType<CountedOperator<Mutation, RealVector>>().Metric.ShouldBe(metric.DefaultValue);
    }

    [Fact]
    public void AListInputMatchesTheConstructorArgumentOfItsName()
    {
        var children = Catalog.Describe("PipelineMutator").Bind(MutatorSlot).Parameters["ChildOperators"];

        children.Parameter.ShouldBeSameAs(MultiOperator<Mutation, RealVector>.ChildOperatorsParameter);
        children.ValueType.ShouldBe(typeof(IOperator<Mutation, RealVector>));
        children.ConstructorArgument.ShouldNotBeNull().Name.ShouldBe("childOperators");
        children.IsRequired.ShouldBeTrue();
    }

    [Fact]
    public void AStrongerSlotRefinesAPartialBindingUntilTheObservationIsChosen()
    {
        var partial = Catalog.Describe("CountedAlgorithm").Bind<IAlgorithm<RealVector>>();
        var narrowed = partial.Bind<IAlgorithm<RealVector, PopulationState<RealVector>>>();
        var observation = narrowed.Parameters["Observation"];

        partial.ConfigurationType.ShouldBe(typeof(CountedAlgorithm<,,>));
        partial.TypeArguments[0].ShouldBe(typeof(RealVector));
        partial.TypeArguments[1].IsGenericParameter.ShouldBeTrue();
        // The earlier binding still holds, so a slot for another candidate conflicts with it.
        Should.Throw<InvalidOperationException>(() => partial.Bind<IAlgorithm<Permutation>>());
        narrowed.TypeArguments[1].ShouldBe(typeof(PopulationState<RealVector>));
        narrowed.TypeArguments[2].IsGenericParameter.ShouldBeTrue();
        narrowed.IsBound.ShouldBeFalse();
        observation.IsRequired.ShouldBeTrue();
        observation.Parameter.ShouldBeNull();
        observation.Choices.ShouldBe<string>(["Calls", "Iterations"], ignoreOrder: true);

        // Each choice builds the narrowed definition with the inferred candidate and search state.
        foreach (var choice in observation.Choices)
        {
            var draft = new ConfigurationDefinition("CountedAlgorithm",
                [("Observation", choice), ("ChildAlgorithm", Algorithm), ("Counter", new ConfigurationDefinition("Counter"))]);
            var built = Catalog.Build<IAlgorithm<RealVector>>(new ConfigurationDocument(draft)).GetType();
            built.GetGenericTypeDefinition().ShouldBe(narrowed.ConfigurationType);
            built.GetGenericArguments().Take(2).ShouldBe<Type>(narrowed.TypeArguments.Take(2));
        }
    }

    // Each row names a slot the configuration cannot fill: an open algorithm, an open operator and a concrete operator.
    [Theory]
    [InlineData("GeneticAlgorithm", typeof(IOperator<Mutation, RealVector>))]
    [InlineData("PipelineMutator", typeof(IOperator<Selection, RealVector>))]
    [InlineData("RealVector.GaussianMutator", typeof(IOperator<Selection, RealVector>))]
    public void BindRejectsAnIncompatibleSlot(string id, Type slot)
    {
        Should.Throw<InvalidOperationException>(() => Catalog.Describe(id).Bind(slot));
    }

    [Fact]
    public void DescribeKnowsOnlyTheSelectedIdentifiers()
    {
        var restricted = Catalog.Where((id, _) => id != "Counted");

        Catalog.Describe("Counted").Id.ShouldBe("Counted");
        Should.Throw<InvalidOperationException>(() => restricted.Describe("Counted"));
        // Identifiers are case-sensitive.
        Should.Throw<InvalidOperationException>(() => Catalog.Describe("counted"));
    }
}
