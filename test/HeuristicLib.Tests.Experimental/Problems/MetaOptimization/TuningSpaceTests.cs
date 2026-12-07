using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.MetaOptimization;

namespace HEAL.HeuristicLib.Tests.Experimental.Problems.MetaOptimization;

public class TuningSpaceTests
{
    private static readonly GaussianMutator Gaussian = new(positions: 0.2, mutationStrength: 0.15);
    private static readonly PolynomialMutator Polynomial = new();

    private static GeneticAlgorithm<RealVector> Ga() => new()
    {
        Creator = new HeuristicLib.Encodings.RealVectors.UniformDistributedCreator(),
        Crossover = SelectFirstParentCrossover<RealVector>.Instance,
        Mutator = Gaussian,
        Selector = new TournamentSelector<RealVector>(3),
    };

    [Fact]
    public void SearchSpace_HoldsOneRealPositionPerRealParameterAndOneIntegerPositionPerIntegerOrChoice()
    {
        var space = TuningSpace.For(Ga())
            .Tune("MutationRate", TuningValues.Between(0.0, 1.0))
            .Tune("Selector.TournamentSize", TuningValues.Between(2, 8))
            .Tune("Mutator", TuningValues.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial))
            .Tune("Mutator.MutationStrength", TuningValues.Between(0.01, 0.5));

        var searchSpace = space.SearchSpace;

        searchSpace.SearchSpace.Minimum.ShouldBe(new RealVector([0.0, 0.01]));
        searchSpace.SearchSpace.Maximum.ShouldBe(new RealVector([1.0, 0.5]));
        searchSpace.SearchSpace2.Minimum.ShouldBe(new IntegerVector([2, 0]));
        searchSpace.SearchSpace2.Maximum.ShouldBe(new IntegerVector([8, 1]));
        space.Paths.ShouldBe(["MutationRate", "Selector.TournamentSize", "Mutator", "Mutator.MutationStrength"]);
        space.SearchSpace.ShouldBeSameAs(searchSpace);
    }

    [Fact]
    public void Decode_SetsEachPathFromItsPositionInOrder()
    {
        var space = TuningSpace.For(Ga())
            .Tune("MutationRate", TuningValues.Between(0.0, 1.0))
            .Tune("Selector.TournamentSize", TuningValues.Between(2, 8))
            .Tune("Mutator.MutationStrength", TuningValues.Between(0.01, 0.5));

        var algorithm = space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.25, 0.4]), new IntegerVector([5])));

        algorithm.ShouldBe(Ga() with
        {
            MutationRate = 0.25,
            Selector = new TournamentSelector<RealVector>(5),
            Mutator = Gaussian with { MutationStrength = 0.4 }
        });
    }

    [Fact]
    public void ComposedPaths_TuneTheSameParametersAsTheirText()
    {
        var byText = TuningSpace.For(Ga())
            .Tune("MutationRate", TuningValues.Between(0.0, 1.0))
            .Tune("Selector.TournamentSize", TuningValues.Between(2, 8))
            .Tune("Mutator.MutationStrength", TuningValues.Between(0.01, 0.5));
        var composed = TuningSpace.For(Ga())
            .Tune(GeneticAlgorithm<RealVector>.MutationRateParameter, TuningValues.Between(0.0, 1.0))
            .Tune(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), TuningValues.Between(2, 8))
            .Tune(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter), TuningValues.Between(0.01, 0.5));
        var genotype = new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.25, 0.4]), new IntegerVector([5]));

        composed.Paths.ShouldBe(byText.Paths);
        composed.SearchSpace.ShouldBe(byText.SearchSpace);
        composed.Decode(genotype).ShouldBe(byText.Decode(genotype));
    }

    [Fact]
    public void ANullableSettingTunesByPathAndByText()
    {
        var byText = TuningSpace.For(Ga()).Tune("MaximumGenerations", TuningValues.Between(1, 10));
        var composed = TuningSpace.For(Ga()).Tune(GeneticAlgorithm<RealVector>.MaximumGenerationsParameter, TuningValues.Between(1, 10));
        var genotype = new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([4]));

        composed.Decode(genotype).ShouldBe(Ga() with { MaximumGenerations = 4 });
        byText.Decode(genotype).ShouldBe(composed.Decode(genotype));
    }

    [Fact]
    public void DescriptorsAndPathsOfAnAncestorTypeTuneADerivedAlgorithm()
    {
        var prototype = new DerivedAlgorithm
        {
            Creator = Ga().Creator,
            Crossover = Ga().Crossover,
            Mutator = Gaussian,
            Selector = Ga().Selector
        };
        var space = TuningSpace.For(prototype)
            .Tune(GeneticAlgorithm<RealVector>.PopulationSizeParameter, TuningValues.Between(1, 100))
            .Tune(GeneticAlgorithm<RealVector>.MaximumGenerationsParameter, TuningValues.Between(1, 10))
            .Tune(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), TuningValues.Between(2, 8));

        DerivedAlgorithm algorithm = space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([50, 4, 5])));

        algorithm.ShouldBe(prototype with { PopulationSize = 50, MaximumGenerations = 4, Selector = new TournamentSelector<RealVector>(5) });
    }

    private sealed record DerivedAlgorithm : GeneticAlgorithm<RealVector>;

    [Fact]
    public void ACountOrFractionTunesOverCountsOrFractions()
    {
        var counts = TuningSpace.For(Ga()).Tune("Mutator.Positions", TuningValues.Between(1, 3));
        var fractions = TuningSpace.For(Ga()).Tune("Mutator.Positions", TuningValues.Between(0.1, 1.0));

        counts.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([1])))
            .Mutator.ShouldBe(Gaussian with { Positions = 1 });
        fractions.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector([1.0]), new IntegerVector(Enumerable.Empty<int>())))
            .Mutator.ShouldBe(Gaussian with { Positions = 1.0 });
    }

    [Fact]
    public void Decode_ReportsAPathAnEarlierChoiceRemoved()
    {
        var space = TuningSpace.For(Ga())
            .Tune("Mutator", TuningValues.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial))
            .Tune("Mutator.MutationStrength", TuningValues.Between(0.01, 0.5));

        Should.Throw<ArgumentException>(() => space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.1]), new IntegerVector([1]))))
            .Message.ShouldContain("Mutator.MutationStrength");
    }

    // The exponential of the logarithm is above 10 and below the largest double.
    [Fact]
    public void LogBetween_ReachesBothBoundsExactly()
    {
        var space = TuningSpace.For(Ga()).Tune("MutationRate", TuningValues.LogBetween(10.0, double.MaxValue));
        var reals = space.SearchSpace.SearchSpace;

        space.Decode(new CompositeGenotype<RealVector, IntegerVector>(reals.Minimum, new IntegerVector(Enumerable.Empty<int>()))).MutationRate.ShouldBe(10.0);
        space.Decode(new CompositeGenotype<RealVector, IntegerVector>(reals.Maximum, new IntegerVector(Enumerable.Empty<int>()))).MutationRate.ShouldBe(double.MaxValue);
    }

    [Fact]
    public void LogBetween_SearchesOrdersOfMagnitudeEvenly()
    {
        var space = TuningSpace.For(Ga())
            .Tune("PopulationSize", TuningValues.LogBetween(1, 100))
            .Tune("Mutator.MutationStrength", TuningValues.LogBetween(0.01, 1.0));
        var minimum = space.SearchSpace.SearchSpace.Minimum;
        var maximum = space.SearchSpace.SearchSpace.Maximum;

        var lowest = Decode(minimum);
        var middle = Decode((minimum + maximum) / 2.0);
        var highest = Decode(maximum);

        lowest.PopulationSize.ShouldBe(1);
        middle.PopulationSize.ShouldBe(7);
        highest.PopulationSize.ShouldBe(100);
        Strength(lowest).ShouldBe(0.01, 1e-12);
        Strength(middle).ShouldBe(0.1, 1e-12);
        Strength(highest).ShouldBe(1.0, 1e-12);

        GeneticAlgorithm<RealVector> Decode(RealVector reals) =>
            space.Decode(new CompositeGenotype<RealVector, IntegerVector>(reals, new IntegerVector(Enumerable.Empty<int>())));

        static double Strength(GeneticAlgorithm<RealVector> algorithm) => ((GaussianMutator)algorithm.Mutator).MutationStrength;
    }

    [Fact]
    public void OneOf_SearchesTheListedNumbers()
    {
        var space = TuningSpace.For(Ga()).Tune("Selector.TournamentSize", TuningValues.OneOf(2, 3, 5, 8));

        var algorithm = space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([2])));

        space.SearchSpace.SearchSpace2.Maximum.ShouldBe(new IntegerVector([3]));
        algorithm.Selector.ShouldBe(new TournamentSelector<RealVector>(5));
    }

    [Fact]
    public void SpacesOverTheSameValuesAreEqual()
    {
        var space = TuningSpace.For(Ga());

        space.Tune("Elites", TuningValues.OneOf(1, 2)).ShouldBe(space.Tune("Elites", TuningValues.OneOf(1, 2)));
        space.Tune("Elites", TuningValues.Between(1, 2)).ShouldNotBe(space.Tune("Elites", TuningValues.OneOf(1, 2)));
    }

    [Fact]
    public void Tune_RejectsAnUnknownPathAndValuesOfAnotherType()
    {
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("Selector.Size", TuningValues.Between(1, 2))).Message.ShouldContain("does not name a parameter");
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("PopulationSize", TuningValues.Between(0.5, 1.5))).Message.ShouldContain("'PopulationSize' is declared as Int32; state bounds of that type");
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("MaximumGenerations", TuningValues.Between(0.5, 1.5))).Message.ShouldContain("'MaximumGenerations' is declared as Int32; state bounds of that type");
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("Mutator", TuningValues.Between(1, 2))).Message.ShouldContain("list its values with TuningValues.OneOf");
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("Mutator", TuningValues.OneOf("gaussian"))).Message.ShouldContain("Mutator");
    }

    // A descriptor of the same name is still another parameter, as it is for a composed path.
    [Fact]
    public void Tune_RejectsADescriptorThePrototypeDoesNotDeclare()
    {
        var undeclared = new Parameter<GeneticAlgorithm<RealVector>, int>("PopulationSize", static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune(undeclared, TuningValues.Between(1, 100))).Message.ShouldContain("names a PopulationSize descriptor that GeneticAlgorithm<RealVector> at the root does not declare");
        TuningSpace.For(Ga()).Tune(GeneticAlgorithm<RealVector>.PopulationSizeParameter, TuningValues.Between(1, 100)).Paths.ShouldBe(["PopulationSize"]);
    }

    [Fact]
    public void TuningValues_RejectBoundsThatHoldNoValue()
    {
        Should.Throw<ArgumentException>(() => TuningValues.Between(double.NaN, 1.0)).ParamName.ShouldBe("minimum");
        Should.Throw<ArgumentException>(() => TuningValues.Between(0.0, double.NaN)).ParamName.ShouldBe("maximum");
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.Between(0.5, 0.1));
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.Between(8, 2));
        Should.Throw<ArgumentException>(() => TuningValues.OneOf<int>());
    }

    [Fact]
    public void LogBetween_RejectsBoundsWithoutALogarithm()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.LogBetween(0, 10));
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.LogBetween(0.0, 1.0));
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.LogBetween(double.NaN, 1.0));
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.LogBetween(0.1, double.PositiveInfinity));
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.LogBetween(0.1, double.NaN));
        Should.Throw<ArgumentOutOfRangeException>(() => TuningValues.LogBetween(0.5, 0.1));
    }
}
