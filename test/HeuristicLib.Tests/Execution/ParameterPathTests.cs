using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Tests.Execution;

// A path names a parameter from a root configuration, for callers that address settings by name.
public class ParameterPathTests
{
    private static readonly GaussianMutator Mutator = new(positions: 0.2, mutationStrength: 0.15);

    private static GeneticAlgorithm<RealVector> Ga(IOperator<Mutation, RealVector>? mutator = null) => new()
    {
        Creator = new UniformDistributedCreator(),
        Crossover = SelectFirstParentCrossover<RealVector>.Instance,
        Mutator = mutator ?? Mutator,
        Selector = new TournamentSelector<RealVector>(3),
    };

    [Fact]
    public void GetParameterValues_ListsAConfigurationsParametersAfterTheSlotThatHoldsIt()
    {
        var paths = Ga().GetParameterValues().Select(value => value.Path).ToList();

        paths.IndexOf("Mutator").ShouldBeLessThan(paths.IndexOf("Mutator.MutationStrength"));
        paths.IndexOf("Mutator.MutationStrength").ShouldBeLessThan(paths.IndexOf("Terminator"));
        paths.ShouldContain("Selector.TournamentSize");
        paths.ShouldContain("PopulationSize");
    }

    [Fact]
    public void GetParameterValues_ReadsTheStoredValues()
    {
        var values = Ga().GetParameterValues().ToDictionary(value => value.Path, value => value.Value);

        values["Mutator.MutationStrength"].ShouldBe(0.15);
        values["Selector.TournamentSize"].ShouldBe(3);
        values["Mutator"].ShouldBeSameAs(Mutator);
    }

    [Fact]
    public void GetParameterValues_ListsASharedConfigurationOnce()
    {
        var cycle = CycleAlgorithm.Create(Ga(), Ga() with { PopulationSize = 20 });

        var paths = cycle.GetParameterValues().Select(value => value.Path).ToList();

        paths.ShouldContain("Algorithms[0].Mutator.MutationStrength");
        paths.ShouldContain("Algorithms[1].Mutator");
        paths.ShouldNotContain("Algorithms[1].Mutator.MutationStrength");
        paths.ShouldContain("Algorithms[1].PopulationSize");
    }

    [Fact]
    public void GetParameterValue_ReadsANestedSettingAndAListEntry()
    {
        var second = Ga() with { PopulationSize = 20 };
        var cycle = CycleAlgorithm.Create(Ga(), second);

        cycle.GetParameterValue("Algorithms[1].PopulationSize").ShouldBe(20);
        cycle.GetParameterValue("Algorithms[1]").ShouldBeSameAs(second);
        cycle.GetParameter("Algorithms[0].Mutator.MutationStrength").ShouldBeSameAs(GaussianMutator.MutationStrengthParameter);
    }

    [Fact]
    public void WithParameterValue_SetsANestedSettingAndLeavesTheReceiver()
    {
        var ga = Ga();

        var changed = ga.WithParameterValue("Mutator.MutationStrength", 0.5);

        changed.Mutator.ShouldBe(Mutator with { MutationStrength = 0.5 });
        changed.ShouldBe(ga with { Mutator = Mutator with { MutationStrength = 0.5 } });
        ga.Mutator.ShouldBeSameAs(Mutator);
    }

    [Fact]
    public void WithParameterValue_ChangesASharedConfigurationWhereverTheGraphHoldsIt()
    {
        var cycle = CycleAlgorithm.Create(Ga(), Ga() with { PopulationSize = 20 });

        var changed = cycle.WithParameterValue("Algorithms[0].Mutator.MutationStrength", 0.5);

        var first = (GeneticAlgorithm<RealVector>)changed.Algorithms[0];
        var second = (GeneticAlgorithm<RealVector>)changed.Algorithms[1];
        ((GaussianMutator)first.Mutator).MutationStrength.ShouldBe(0.5);
        second.Mutator.ShouldBeSameAs(first.Mutator);
    }

    [Fact]
    public void WithParameterValue_KeepsAReferenceListEntryNamingTheChangedConfiguration()
    {
        var ga = Ga();

        var changed = ga.Sharing(ga.Mutator).WithParameterValue("ChildAlgorithm.Mutator.MutationStrength", 0.5);

        var mutator = ((GeneticAlgorithm<RealVector>)changed.ChildAlgorithm).Mutator;
        ((GaussianMutator)mutator).MutationStrength.ShouldBe(0.5);
        changed.Shared[0].ShouldBeSameAs(mutator);
    }

    [Fact]
    public void WithParameterValue_ReplacesAConfigurationAndAListEntry()
    {
        var replacement = new PolynomialMutator();
        var other = Ga() with { PopulationSize = 20 };
        var cycle = CycleAlgorithm.Create(Ga(), Ga());

        cycle.WithParameterValue("Algorithms[0].Mutator", replacement).Algorithms[0].ShouldBe(Ga(replacement));
        cycle.WithParameterValue("Algorithms[1]", other).Algorithms.ShouldBe([Ga(), other]);
    }

    [Fact]
    public void WithParameterValue_ForAConfigurationOfUnknownType_ReturnsTheChangedGraph()
    {
        IConfigurationNode ga = Ga();

        var changed = ga.WithParameterValue("PopulationSize", 20);

        changed.ShouldBe(Ga() with { PopulationSize = 20 });
    }

    [Theory]
    [InlineData("PopulationSize", 20L, 20)]
    [InlineData("PopulationSize", 20.0, 20)]
    [InlineData("MutationRate", 1, 1.0)]
    [InlineData("MutationRate", 1L, 1.0)]
    [InlineData("MaximumGenerations", 7L, 7)]
    public void WithParameterValue_ConvertsANumberThatLosesNothing(string path, object value, object expected)
    {
        Ga().WithParameterValue(path, value).GetParameterValue(path).ShouldBe(expected);
    }

    [Theory]
    [InlineData("PopulationSize", 2.5)]
    [InlineData("PopulationSize", 3_000_000_000L)]
    [InlineData("PopulationSize", true)]
    [InlineData("PopulationSize", "20")]
    [InlineData("MutationRate", null)]
    public void WithParameterValue_RejectsAValueThatDoesNotFit(string path, object? value)
    {
        Should.Throw<ArgumentException>(() => Ga().WithParameterValue(path, value)).Message.ShouldContain($"'{path}'");
    }

    [Theory]
    [InlineData("Selector.Size", "TournamentSelector<RealVector> at 'Selector' declares the parameters TournamentSize")]
    [InlineData("Size", "at the root declares the parameters")]
    [InlineData("PopulationSize.Value", "holds the setting")]
    [InlineData("Terminator.MaximumIterations", "which is empty")]
    [InlineData("Mutator[0]", "holds no list of configurations")]
    [InlineData("Algorithms.PopulationSize", "as in 'Algorithms[0]'")]
    [InlineData("Algorithms[2]", "which holds 2 configurations")]
    [InlineData("Algorithms[0]..PopulationSize", "is not a parameter path")]
    [InlineData("Algorithms[x]", "is not a parameter path")]
    public void GetParameterValue_ReportsWhereThePathFails(string path, string reason)
    {
        var configuration = path.StartsWith("Algorithms") ? (IConfigurationNode)CycleAlgorithm.Create(Ga(), Ga()) : Ga();

        Should.Throw<ArgumentException>(() => configuration.GetParameterValue(path)).Message.ShouldContain(reason);
    }

    private static readonly ParameterPath<GeneticAlgorithm<RealVector>, double> Strength =
        GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter);

    [Fact]
    public void ComposedPath_NamesTheSameParameterAsItsText()
    {
        Strength.Text.ShouldBe("Mutator.MutationStrength");
        Strength.Parameter.ShouldBeSameAs(GaussianMutator.MutationStrengthParameter);
        Ga().GetParameterValue(Strength).ShouldBe(0.15);
        Ga().WithParameterValue(Strength, 0.5).ShouldBe(Ga().WithParameterValue("Mutator.MutationStrength", 0.5));
    }

    [Fact]
    public void ComposedPaths_AreEqualWhenTheyConsistOfTheSameSteps()
    {
        GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter).ShouldBe(Strength);
        GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.PositionsParameter).ShouldNotBe(
            GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter) as object);
    }

    [Fact]
    public void ComposedPath_SelectsAListEntry()
    {
        var cycle = CycleAlgorithm.Create(Ga(), Ga() with { PopulationSize = 20 });
        var size = CycleAlgorithm<RealVector, PopulationState<RealVector>>.AlgorithmsParameter.At(1).Then(GeneticAlgorithm<RealVector>.PopulationSizeParameter);

        size.Text.ShouldBe("Algorithms[1].PopulationSize");
        cycle.GetParameterValue(size).ShouldBe(20);
        cycle.WithParameterValue(size, 30).Algorithms[1].ShouldBe(Ga() with { PopulationSize = 30 });
    }

    [Fact]
    public void ComposedPath_IndexesAListItReachesThroughAnotherSlot()
    {
        var sharing = CycleAlgorithm.Create(Ga(), Ga()).Sharing(Mutator);
        var second = WrappingAlgorithm<RealVector, PopulationState<RealVector>>.ChildAlgorithmParameter
            .Then(CycleAlgorithm<RealVector, PopulationState<RealVector>>.AlgorithmsParameter)
            .At(1);

        second.Text.ShouldBe("ChildAlgorithm.Algorithms[1]");
        sharing.GetParameterValue(second).ShouldBe(Ga());
    }

    [Fact]
    public void ComposedPath_ReportsASlotHoldingAConfigurationThatDoesNotDeclareTheNextParameter()
    {
        Should.Throw<ArgumentException>(() => Ga(new PolynomialMutator()).GetParameterValue(Strength))
            .Message.ShouldContain("'Mutator.MutationStrength' expects GaussianMutator at 'Mutator', which holds PolynomialMutator");
    }

    [Fact]
    public void ComposedPath_MatchesTheDescriptorItWasComposedFrom()
    {
        var limit = new Parameter<GaussianMutator, double>(nameof(GaussianMutator.MutationStrength), static mutator => mutator.MutationStrength,
            static (mutator, value) => mutator with { MutationStrength = value });

        Should.Throw<ArgumentException>(() => Ga().GetParameterValue(GeneticAlgorithm<RealVector>.MutatorParameter.Then(limit)));
    }

    [Fact]
    public void Descriptor_IsAPathOfLengthOne()
    {
        ParameterPath<GeneticAlgorithm<RealVector>, int> size = GeneticAlgorithm<RealVector>.PopulationSizeParameter;

        size.Text.ShouldBe("PopulationSize");
        Ga().WithParameterValue(size, 20).PopulationSize.ShouldBe(20);
    }

    [Fact]
    public void Range_IsDeclaredOnTheDescriptor()
    {
        GeneticAlgorithm<RealVector>.MutationRateParameter.Range.ShouldBe(ParameterRange.Between(0.0, 1.0));
        Ga().GetParameter("Selector.TournamentSize").Range.ShouldBe(ParameterRange.AtLeast(1));
        GeneticAlgorithm<RealVector>.ElitesParameter.Range.ShouldBeNull();
    }

    [Fact]
    public void Range_MustBeOfTheDeclaredType()
    {
        Should.Throw<ArgumentException>(() => new Parameter<GeneticAlgorithm<RealVector>, double>("Rate", static ga => ga.MutationRate, static (ga, value) => ga with { MutationRate = value })
        {
            Range = ParameterRange.Between(0, 1)
        });
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.Between(2, 1));
        new Parameter<GeneticAlgorithm<RealVector>, int?>("Limit", static ga => ga.MaximumGenerations, static (ga, value) => ga with { MaximumGenerations = value })
        {
            Range = ParameterRange.AtLeast(1)
        }.Range.ShouldBe(ParameterRange.AtLeast(1));
    }
}
