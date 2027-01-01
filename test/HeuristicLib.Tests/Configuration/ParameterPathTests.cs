using System.Globalization;
using System.Numerics;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A path names a parameter from a root configuration, for callers that address settings by name.
public class ParameterPathTests
{
    private static readonly GaussianMutator Mutator = new(positions: 0.2, mutationStrength: 0.15);

    private static GeneticAlgorithm<RealVector> Ga(IOperator<Mutation, RealVector>? mutator = null)
    {
        return new()
        {
            Creator = new UniformDistributedCreator(),
            Crossover = SelectFirstParentCrossover<RealVector>.Instance,
            Mutator = mutator ?? Mutator,
            Selector = new TournamentSelector<RealVector>(3),
        };
    }

    // An evaluator cache, whose size limit is a long.
    private static GeneticAlgorithm<RealVector> CachedGa() => Ga() with { Evaluator = Ga().Evaluator.Cached() };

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
        values["Selector.TournamentSize"].ShouldBe(CountOrFraction.FromCount(3));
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
    [InlineData("PopulationSize", (short)20, 20)]
    [InlineData("MutationRate", 1, 1.0)]
    [InlineData("MutationRate", 1L, 1.0)]
    [InlineData("MutationRate", 0.5f, 0.5)]
    [InlineData("MutationRate", 9_007_199_254_740_992L, 9_007_199_254_740_992.0)]
    [InlineData("MutationRate", long.MinValue, -9_223_372_036_854_775_808.0)]
    [InlineData("MaximumGenerations", 7L, 7)]
    public void WithParameterValue_ConvertsANumberThatLosesNothing(string path, object value, object expected)
    {
        Ga().WithParameterValue(path, value).GetParameterValue(path).ShouldBe(expected);
    }

    [Theory]
    [InlineData(20, 20L)]
    [InlineData(20.0, 20L)]
    [InlineData(-9_223_372_036_854_775_808.0, long.MinValue)]
    public void WithParameterValue_ConvertsANumberThatLosesNothingToALong(object value, long expected)
    {
        CachedGa().WithParameterValue("Evaluator.SizeLimit", value).GetParameterValue("Evaluator.SizeLimit").ShouldBe(expected);
    }

    [Theory]
    [InlineData(2.5)]
    [InlineData(9_223_372_036_854_775_808.0)]
    [InlineData(ulong.MaxValue)]
    public void WithParameterValue_RejectsANumberThatDoesNotFitALong(object value)
    {
        Should.Throw<ArgumentException>(() => CachedGa().WithParameterValue("Evaluator.SizeLimit", value)).Message.ShouldContain("'Evaluator.SizeLimit'");
    }

    [Fact]
    public void WithParameterValue_ConvertsADecimalThatLosesNothing()
    {
        Ga().WithParameterValue("PopulationSize", 20m).PopulationSize.ShouldBe(20);
        Ga().WithParameterValue("PopulationSize", 20.000m).PopulationSize.ShouldBe(20);
        Ga().WithParameterValue("PopulationSize", 20UL).PopulationSize.ShouldBe(20);
        Ga().WithParameterValue("MutationRate", 0.5m).MutationRate.ShouldBe(0.5);
        Ga().WithParameterValue("Mutator.Positions", 1m).GetParameterValue("Mutator.Positions").ShouldBe(CountOrFraction.FromFraction(1.0));
    }

    [Fact]
    public void WithParameterValue_RejectsADecimalThatWouldLoseItsFraction()
    {
        Should.Throw<ArgumentException>(() => Ga().WithParameterValue("PopulationSize", 20.5m)).Message.ShouldContain("'PopulationSize'");
    }

    // A number converts when converting the result back gives it again: 2^24 + 1 needs 25 significant bits, which a float lacks.
    [Theory]
    [InlineData("Float", 16_777_216, 16_777_216f)]
    [InlineData("Float", 0.5, 0.5f)]
    [InlineData("Float", double.NegativeInfinity, float.NegativeInfinity)]
    [InlineData("Byte", 255L, (byte)255)]
    [InlineData("Byte", 3.0, (byte)3)]
    [InlineData("UnsignedLong", 18_446_744_073_709_551_615UL, 18_446_744_073_709_551_615UL)]
    [InlineData("UnsignedLong", 9_223_372_036_854_775_808.0, 9_223_372_036_854_775_808UL)]
    public void WithParameterValue_ConvertsToEveryNumericType(string path, object value, object expected)
    {
        new Numbers().WithParameterValue(path, value).GetParameterValue(path).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Float", 16_777_217)]
    [InlineData("Float", 0.1)]
    [InlineData("Byte", 256)]
    [InlineData("Byte", -1)]
    [InlineData("UnsignedLong", -1L)]
    [InlineData("Decimal", double.NaN)]
    [InlineData("Decimal", 1e-30)]
    public void WithParameterValue_RejectsANumberANumericTypeCannotHold(string path, object value)
    {
        Should.Throw<ArgumentException>(() => new Numbers().WithParameterValue(path, value)).Message.ShouldContain($"'{path}'");
    }

    [Fact]
    public void WithParameterValue_ConvertsABinaryNumberToADecimal()
    {
        new Numbers().WithParameterValue("Decimal", 0.5).Decimal.ShouldBe(0.5m);
        new Numbers().WithParameterValue("Decimal", 0.25f).Decimal.ShouldBe(0.25m);
        new Numbers().WithParameterValue("Decimal", 3).Decimal.ShouldBe(3m);
    }

    [Fact]
    public void WithParameterValue_TakesAnIntegerAsACountAndARealNumberAsAFraction()
    {
        Positions(1).ShouldBe(CountOrFraction.FromCount(1));
        Positions(1L).ShouldBe(CountOrFraction.FromCount(1));
        Positions(1.0).ShouldBe(CountOrFraction.FromFraction(1.0));
        Positions(0.5f).ShouldBe(CountOrFraction.FromFraction(0.5));
        Ga(new PolynomialMutator()).WithParameterValue("Mutator.Positions", 2).GetParameterValue("Mutator.Positions").ShouldBe(CountOrFraction.FromCount(2));

        static object? Positions(object value) => Ga().WithParameterValue("Mutator.Positions", value).GetParameterValue("Mutator.Positions");
    }

    [Theory]
    [InlineData("Mutator.Positions", 3_000_000_000L)]
    [InlineData("Mutator.Positions", true)]
    [InlineData("Mutator.Positions", "1")]
    [InlineData("PopulationSize", 2.5)]
    [InlineData("PopulationSize", 3_000_000_000L)]
    [InlineData("PopulationSize", true)]
    [InlineData("PopulationSize", "20")]
    [InlineData("PopulationSize", DayOfWeek.Monday)]
    [InlineData("MutationRate", null)]
    [InlineData("MutationRate", long.MaxValue)]
    [InlineData("MutationRate", 9_007_199_254_740_993L)]
    [InlineData("MutationRate", ulong.MaxValue)]
    public void WithParameterValue_RejectsAValueThatDoesNotFit(string path, object? value)
    {
        Should.Throw<ArgumentException>(() => Ga().WithParameterValue(path, value)).Message.ShouldContain($"'{path}'");
    }

    [Theory]
    [InlineData("Refiner")] // generated, optional child
    [InlineData("MaximumGenerations")] // generated, nullable value type
    public void WithParameterValue_ClearsAnOptionalParameter(string path)
    {
        var configured = Ga() with { Refiner = NoChangeOperator<Refinement, RealVector>.Instance, MaximumGenerations = 5 };

        configured.WithParameterValue(path, null).GetParameterValue(path).ShouldBeNull();
    }

    [Theory]
    [InlineData("Algorithms[0].Mutator")]
    [InlineData("Algorithms[0]")]
    [InlineData("Algorithms")]
    public void WithParameterValue_RejectsNullForARequiredConfiguration(string path)
    {
        var cycle = CycleAlgorithm.Create(Ga(), Ga());

        Should.Throw<ArgumentException>(() => cycle.WithParameterValue(path, null)).Message.ShouldContain($"'{path}'");
    }

    private sealed record Labels<T>(string Title, string? Note, T Value) : IConfigurationNode
    {
        public static Parameter<Labels<T>, string> TitleParameter { get; } =
            new(nameof(Title), static labels => labels.Title, static (labels, value) => labels with { Title = value });

        public static Parameter<Labels<T>, string?> NoteParameter { get; } =
            new(nameof(Note), static labels => labels.Note, static (labels, value) => labels with { Note = value }) { IsNullable = true };

        // A type argument that cannot hold null overrules the declaration.
        public static Parameter<Labels<T>, T> ValueParameter { get; } =
            new(nameof(Value), static labels => labels.Value, static (labels, value) => labels with { Value = value }) { StopsWalk = true, IsNullable = true };

        public static Parameter<Labels<T>, T> UnmarkedParameter { get; } =
            new("Unmarked", static labels => labels.Value, static (labels, value) => labels with { Value = value }) { StopsWalk = true };

        public IReadOnlyList<IParameter> GetParameters() => [TitleParameter, NoteParameter, ValueParameter];
    }

    [Fact]
    public void AHandwrittenDescriptor_TakesNullOnlyWhenItSaysSo()
    {
        var labels = new Labels<int?>("title", "note", 1);

        labels.WithParameterValue("Note", null).Note.ShouldBeNull();
        labels.WithParameterValue("Value", null).Value.ShouldBeNull();
        Labels<int?>.UnmarkedParameter.IsNullable.ShouldBeTrue();
        Labels<string>.UnmarkedParameter.IsNullable.ShouldBeFalse();
        Labels<string>.ValueParameter.IsNullable.ShouldBeTrue();
        Should.Throw<ArgumentException>(() => labels.WithParameterValue("Title", null)).Message.ShouldContain("'Title'");
        Should.Throw<ArgumentException>(() => new Labels<int>("title", "note", 1).WithParameterValue("Value", null)).Message.ShouldContain("'Value'");
    }

    [Fact]
    public void WithParameterValue_ReportsTheListTypeAListParameterHolds()
    {
        var cycle = CycleAlgorithm.Create(Ga(), Ga());

        var message = Should.Throw<ArgumentException>(() => cycle.WithParameterValue("Algorithms", new IAlgorithm<RealVector, PopulationState<RealVector>>[] { Ga() })).Message;

        message.ShouldContain("declared as a ValueArray<IAlgorithm<RealVector, PopulationState<RealVector>>>");
        message.ShouldContain("cannot hold a IAlgorithm<RealVector, PopulationState<RealVector>>[]");
    }

    [Fact]
    public void WithParameterValue_ReportsTheListTypeAReferenceParameterHolds()
    {
        var ga = Ga();
        var sharing = ga.Sharing(ga.Mutator);

        Should.Throw<ArgumentException>(() => sharing.WithParameterValue("Shared", ga.Mutator))
            .Message.ShouldContain("declared as a ValueArray<IConfigurationNode>");
    }

    [Fact]
    public void WithParameterValue_ReportsANumberOfAnotherRuntimeThatDoesNotFit()
    {
        Ga().WithParameterValue("PopulationSize", new ForeignInteger(20)).PopulationSize.ShouldBe(20);

        var failure = Should.Throw<ArgumentException>(() => Ga().WithParameterValue("PopulationSize", new ForeignInteger(BigInteger.Pow(2, 80))));

        failure.Message.ShouldContain("'PopulationSize'");
        failure.InnerException.ShouldBeOfType<InvalidCastException>();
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
    [InlineData("Algorithms[0\0]", "is not a parameter path")]
    [InlineData("Mutator.Positions]", "is not a parameter path")]
    [InlineData("[0]", "is not a parameter path")]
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
        Strength.GetParameter(Ga()).ShouldBeSameAs(GaussianMutator.MutationStrengthParameter);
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
            .Message.ShouldContain("'Mutator.MutationStrength' names a MutationStrength descriptor that PolynomialMutator at 'Mutator' does not declare");
    }

    [Fact]
    public void ComposedPath_MatchesTheDescriptorItWasComposedFrom()
    {
        var limit = new Parameter<GaussianMutator, double>(nameof(GaussianMutator.MutationStrength), static mutator => mutator.MutationStrength,
            static (mutator, value) => mutator with { MutationStrength = value });

        Should.Throw<ArgumentException>(() => Ga().GetParameterValue(GeneticAlgorithm<RealVector>.MutatorParameter.Then(limit)))
            .Message.ShouldContain("names a MutationStrength descriptor that GaussianMutator at 'Mutator' does not declare");
    }

    [Fact]
    public void ComposedPath_ReadsAListAsTheDeclaredListType()
    {
        var holder = new BundleHolder(new Bundle([Mutator]));

        holder.GetParameterValue(BundleHolder.BundleParameter.Then(Bundle.MutatorsParameter)).ShouldBe([Mutator]);
    }

    [Fact]
    public void Descriptor_IsAPathOfLengthOne()
    {
        ParameterPath<GeneticAlgorithm<RealVector>, int> size = GeneticAlgorithm<RealVector>.PopulationSizeParameter;

        size.Text.ShouldBe("PopulationSize");
        Ga().WithParameterValue(size, 20).PopulationSize.ShouldBe(20);
    }

    // A combining accent, a letter number and a connector are part of C# identifiers; a formatting character is dropped from them.
    [Theory]
    [InlineData("_size")]
    [InlineData("Größe")]
    [InlineData("Größe")]
    [InlineData("event")]
    [InlineData("Ⅻfold")]
    [InlineData("left‿right")]
    public void Descriptor_TakesANameACSharpIdentifierCanHave(string name)
    {
        new Parameter<Numbers, float>(name, static numbers => numbers.Float, static (numbers, value) => numbers with { Float = value }).Name.ShouldBe(name);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("1st")]
    [InlineData("Mutator.Positions")]
    [InlineData("Algorithms[0]")]
    [InlineData("population size")]
    [InlineData("Si‍ze")]
    public void Descriptors_RejectANameNoCSharpIdentifierCanHave(string name)
    {
        Should.Throw<ArgumentException>(() => new Parameter<Numbers, float>(name, static numbers => numbers.Float, static (numbers, value) => numbers with { Float = value }));
        Should.Throw<ArgumentException>(() => new ReferenceParameter<Bundle>(name, static _ => [], static (bundle, _) => bundle))
            .Message.ShouldContain("is not a parameter name");
    }

    [Fact]
    public void Constructor_MakesAPathOfAListDescriptor()
    {
        var cycle = CycleAlgorithm.Create(Ga(), Ga());
        var algorithms = new ParameterPath<CycleAlgorithm<RealVector, PopulationState<RealVector>>, ValueArray<IAlgorithm<RealVector, PopulationState<RealVector>>>>(
            CycleAlgorithm<RealVector, PopulationState<RealVector>>.AlgorithmsParameter);

        algorithms.Text.ShouldBe("Algorithms");
        cycle.GetParameterValue(algorithms).ShouldBe(cycle.Algorithms.ToValueArray());
    }

    [Fact]
    public void Parse_MakesAPathOfNamesThatFitsEveryConfigurationDeclaringThem()
    {
        var positions = ParameterPath.Parse("Mutator.Positions");

        positions.GetParameter(Ga()).ShouldBeSameAs(GaussianMutator.PositionsParameter);
        positions.GetParameter(Ga(new PolynomialMutator())).ShouldBeSameAs(PolynomialMutator.PositionsParameter);
        ParameterPath.Parse("Algorithms[00].PopulationSize").ShouldBe(ParameterPath.Parse("Algorithms[0].PopulationSize"));
    }

    [Fact]
    public void Then_ContinuesADescriptorByName()
    {
        var polynomial = new PolynomialMutator();
        var positions = GeneticAlgorithm<RealVector>.MutatorParameter.Then("Positions");
        var second = CycleAlgorithm<RealVector, PopulationState<RealVector>>.AlgorithmsParameter.At(1).Then("Mutator").Then("Positions");

        positions.Text.ShouldBe("Mutator.Positions");
        positions.GetParameter(Ga()).ShouldBeSameAs(GaussianMutator.PositionsParameter);
        positions.WithValue(Ga(polynomial), 1).ShouldBe(Ga(polynomial with { Positions = 1 }));
        second.Text.ShouldBe("Algorithms[1].Mutator.Positions");
        second.GetParameter(CycleAlgorithm.Create(Ga(), Ga(polynomial))).ShouldBeSameAs(PolynomialMutator.PositionsParameter);
    }

    // The first step still requires its descriptor, and the name requires a configuration that declares one.
    [Fact]
    public void APathOfADescriptorAndAName_ReportsTheStepThatDoesNotFit()
    {
        var strength = GeneticAlgorithm<RealVector>.MutatorParameter.Then("MutationStrength");
        var evolutionStrategy = new EvolutionStrategy<RealVector> { Creator = Ga().Creator, Mutator = Ga().Mutator };

        Should.Throw<ArgumentException>(() => strength.GetValue(Ga(new PolynomialMutator())))
            .Message.ShouldContain("'Mutator.MutationStrength' does not name a parameter: PolynomialMutator at 'Mutator' declares");
        Should.Throw<ArgumentException>(() => strength.GetValue(evolutionStrategy))
            .Message.ShouldContain("names a Mutator descriptor that EvolutionStrategy<RealVector> at the root does not declare");
        Should.Throw<ArgumentException>(() => GeneticAlgorithm<RealVector>.MutatorParameter.Then("Positions.")).Message.ShouldContain("is not a parameter path");
    }

    [Fact]
    public void PathOfAString_ReadsAndSetsValuesWithoutAStaticType()
    {
        var path = ParameterPath.Parse("Mutator.MutationStrength");

        path.GetValue(Ga()).ShouldBe(0.15);
        path.WithValue(Ga(), 1).ShouldBe(Ga().WithParameterValue(Strength, 1.0));
    }

    // A consumer configuration whose list parameter stores another list type than the declared ValueArray.
    private sealed record Bundle(ImmutableList<GaussianMutator> Mutators) : IConfigurationNode
    {
        public static Parameter<Bundle, ValueArray<GaussianMutator>> MutatorsParameter { get; } =
            new(nameof(Mutators), static bundle => [.. bundle.Mutators], static (bundle, value) => bundle with { Mutators = [.. value] });

        public IReadOnlyList<IParameter> GetParameters() => [MutatorsParameter];
    }

    private sealed record BundleHolder(Bundle Bundle) : IConfigurationNode
    {
        public static Parameter<BundleHolder, Bundle> BundleParameter { get; } =
            new(nameof(Bundle), static holder => holder.Bundle, static (holder, value) => holder with { Bundle = value });

        public IReadOnlyList<IParameter> GetParameters() => [BundleParameter];
    }

    private sealed record Numbers : IConfigurationNode
    {
        public float Float { get; init; }
        public byte Byte { get; init; }
        public ulong UnsignedLong { get; init; }
        public decimal Decimal { get; init; }

        public static Parameter<Numbers, float> FloatParameter { get; } = new(nameof(Float), static numbers => numbers.Float, static (numbers, value) => numbers with { Float = value });
        public static Parameter<Numbers, byte> ByteParameter { get; } = new(nameof(Byte), static numbers => numbers.Byte, static (numbers, value) => numbers with { Byte = value });
        public static Parameter<Numbers, ulong> UnsignedLongParameter { get; } = new(nameof(UnsignedLong), static numbers => numbers.UnsignedLong, static (numbers, value) => numbers with { UnsignedLong = value });
        public static Parameter<Numbers, decimal> DecimalParameter { get; } = new(nameof(Decimal), static numbers => numbers.Decimal, static (numbers, value) => numbers with { Decimal = value });

        public IReadOnlyList<IParameter> GetParameters() => [FloatParameter, ByteParameter, UnsignedLongParameter, DecimalParameter];
    }

    // A number of another runtime that reports a type its value may not fit, as a Python integer does.
    private sealed class ForeignInteger(BigInteger value) : IConvertible
    {
        public TypeCode GetTypeCode() => TypeCode.Int64;

        public long ToInt64(IFormatProvider? provider)
        {
            return value >= long.MinValue && value <= long.MaxValue ? (long)value : throw new InvalidCastException("The integer does not fit a long.");
        }

        public override string ToString() => value.ToString(CultureInfo.InvariantCulture);

        public string ToString(IFormatProvider? provider) => value.ToString(provider);

        public bool ToBoolean(IFormatProvider? provider) => throw new NotSupportedException();

        public byte ToByte(IFormatProvider? provider) => throw new NotSupportedException();

        public char ToChar(IFormatProvider? provider) => throw new NotSupportedException();

        public DateTime ToDateTime(IFormatProvider? provider) => throw new NotSupportedException();

        public decimal ToDecimal(IFormatProvider? provider) => throw new NotSupportedException();

        public double ToDouble(IFormatProvider? provider) => throw new NotSupportedException();

        public short ToInt16(IFormatProvider? provider) => throw new NotSupportedException();

        public int ToInt32(IFormatProvider? provider) => throw new NotSupportedException();

        public sbyte ToSByte(IFormatProvider? provider) => throw new NotSupportedException();

        public float ToSingle(IFormatProvider? provider) => throw new NotSupportedException();

        public object ToType(Type conversionType, IFormatProvider? provider) => throw new NotSupportedException();

        public ushort ToUInt16(IFormatProvider? provider) => throw new NotSupportedException();

        public uint ToUInt32(IFormatProvider? provider) => throw new NotSupportedException();

        public ulong ToUInt64(IFormatProvider? provider) => throw new NotSupportedException();
    }
}
