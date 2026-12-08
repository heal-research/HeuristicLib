using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.MetaOptimization;

namespace HEAL.HeuristicLib.Tests.Experimental.Problems.MetaOptimization;

public class ParameterSpaceTests
{
    private static readonly GaussianMutator Gaussian = new(positions: 0.2, mutationStrength: 0.15);
    private static readonly PolynomialMutator Polynomial = new();

    private static GeneticAlgorithm<RealVector> Ga()
    {
        return new()
        {
            Creator = new HeuristicLib.Encodings.RealVectors.UniformDistributedCreator(),
            Crossover = SelectFirstParentCrossover<RealVector>.Instance,
            Mutator = Gaussian,
            Selector = new TournamentSelector<RealVector>(3),
        };
    }

    [Fact]
    public void SearchSpace_HoldsOneRealPositionPerRealParameterAndOneIntegerPositionPerIntegerOrChoice()
    {
        var space = Ga().AsParameterSpace()
            .VaryBy("MutationRate", ParameterDomain.Between(0.0, 1.0))
            .VaryBy("Selector.TournamentSize", ParameterDomain.Between(2, 8))
            .VaryBy("Mutator", ParameterDomain.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial))
            .VaryBy("Mutator.MutationStrength", ParameterDomain.Between(0.01, 0.5));

        var searchSpace = space.SearchSpace;

        searchSpace.SearchSpace1.Minimum.ShouldBe(new RealVector([0.0, 0.01]));
        searchSpace.SearchSpace1.Maximum.ShouldBe(new RealVector([1.0, 0.5]));
        searchSpace.SearchSpace2.Minimum.ShouldBe(new IntegerVector([2, 0]));
        searchSpace.SearchSpace2.Maximum.ShouldBe(new IntegerVector([8, 1]));
        space.Paths.ShouldBe(["MutationRate", "Selector.TournamentSize", "Mutator", "Mutator.MutationStrength"]);
        space.SearchSpace.ShouldBeSameAs(searchSpace);
    }

    [Fact]
    public void Decode_SetsEachPathFromItsPositionInOrder()
    {
        var space = Ga().AsParameterSpace()
            .VaryBy("MutationRate", ParameterDomain.Between(0.0, 1.0))
            .VaryBy("Selector.TournamentSize", ParameterDomain.Between(2, 8))
            .VaryBy("Mutator.MutationStrength", ParameterDomain.Between(0.01, 0.5));

        var algorithm = space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.25, 0.4]), new IntegerVector([5])));

        algorithm.ShouldBe(Ga() with
        {
            MutationRate = 0.25,
            Selector = new TournamentSelector<RealVector>(5),
            Mutator = Gaussian with { MutationStrength = 0.4 }
        });
    }

    [Fact]
    public void ComposedPaths_VaryTheSameParametersAsTheirText()
    {
        var byText = Ga().AsParameterSpace()
            .VaryBy("MutationRate", ParameterDomain.Between(0.0, 1.0))
            .VaryBy("Selector.TournamentSize", ParameterDomain.Between(2, 8))
            .VaryBy("Mutator.MutationStrength", ParameterDomain.Between(0.01, 0.5));
        var composed = Ga().AsParameterSpace()
            .VaryBy(GeneticAlgorithm<RealVector>.MutationRateParameter, ParameterDomain.Between(0.0, 1.0))
            .VaryBy(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), ParameterDomain.Between(2, 8))
            .VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter), ParameterDomain.Between(0.01, 0.5));
        var genotype = new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.25, 0.4]), new IntegerVector([5]));

        composed.Paths.ShouldBe(byText.Paths);
        composed.SearchSpace.ShouldBe(byText.SearchSpace);
        composed.Decode(genotype).ShouldBe(byText.Decode(genotype));
    }

    [Fact]
    public void ANullableSettingVariesByPathAndByText()
    {
        var byText = Ga().AsParameterSpace().VaryBy("MaximumGenerations", ParameterDomain.Between(1, 10));
        var composed = Ga().AsParameterSpace().VaryBy(GeneticAlgorithm<RealVector>.MaximumGenerationsParameter, ParameterDomain.Between(1, 10));
        var genotype = new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([4]));

        composed.Decode(genotype).ShouldBe(Ga() with { MaximumGenerations = 4 });
        byText.Decode(genotype).ShouldBe(composed.Decode(genotype));
    }

    [Fact]
    public void DescriptorsAndPathsOfAnAncestorTypeVaryADerivedAlgorithm()
    {
        var prototype = new DerivedAlgorithm
        {
            Creator = Ga().Creator,
            Crossover = Ga().Crossover,
            Mutator = Gaussian,
            Selector = Ga().Selector
        };
        var space = prototype.AsParameterSpace()
            .VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, ParameterDomain.Between(1, 100))
            .VaryBy(GeneticAlgorithm<RealVector>.MaximumGenerationsParameter, ParameterDomain.Between(1, 10))
            .VaryBy(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), ParameterDomain.Between(2, 8));

        DerivedAlgorithm algorithm = space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([50, 4, 5])));

        algorithm.ShouldBe(prototype with { PopulationSize = 50, MaximumGenerations = 4, Selector = new TournamentSelector<RealVector>(5) });
    }

    private sealed record DerivedAlgorithm : GeneticAlgorithm<RealVector>;

    [Fact]
    public void ACountOrFractionVariesOverCountsOrFractions()
    {
        var counts = Ga().AsParameterSpace().VaryBy("Mutator.Positions", ParameterDomain.Between(1, 3));
        var fractions = Ga().AsParameterSpace().VaryBy("Mutator.Positions", ParameterDomain.Between(0.1, 1.0));

        counts.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([1])))
            .Mutator.ShouldBe(Gaussian with { Positions = 1 });
        fractions.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector([1.0]), new IntegerVector(Enumerable.Empty<int>())))
            .Mutator.ShouldBe(Gaussian with { Positions = 1.0 });
    }

    [Fact]
    public void AComposedPathTakesBoundsForACountOrFraction()
    {
        var space = Ga().AsParameterSpace()
            .VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.PositionsParameter), ParameterDomain.Between(1, 3));

        space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([2])))
            .Mutator.ShouldBe(Gaussian with { Positions = 2 });
    }

    // Each mutator declares its own Positions descriptor, so only a name fits both.
    [Fact]
    public void Decode_FollowsANameToTheConfigurationAnEarlierChoicePlaced()
    {
        var mutators = Ga().AsParameterSpace().VaryBy("Mutator", ParameterDomain.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial));
        var domain = ParameterDomain.Between(0.1, 1.0);
        var byText = mutators.VaryBy("Mutator.Positions", domain);
        var byName = mutators.VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then("Positions"), domain);
        var byDescriptor = mutators.VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.PositionsParameter), domain);
        var genotype = new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.4]), new IntegerVector([1]));

        byText.Decode(genotype).Mutator.ShouldBe(Polynomial with { Positions = 0.4 });
        byName.Decode(genotype).Mutator.ShouldBe(Polynomial with { Positions = 0.4 });
        Should.Throw<ArgumentException>(() => byDescriptor.Decode(genotype))
            .Message.ShouldContain("names a Positions descriptor that PolynomialMutator at 'Mutator' does not declare");
    }

    [Fact]
    public void Decode_ReportsAPathAnEarlierChoiceRemoved()
    {
        var space = Ga().AsParameterSpace()
            .VaryBy("Mutator", ParameterDomain.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial))
            .VaryBy("Mutator.MutationStrength", ParameterDomain.Between(0.01, 0.5));

        Should.Throw<ArgumentException>(() => space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.1]), new IntegerVector([1]))))
            .Message.ShouldContain("Mutator.MutationStrength");
    }

    // The exponential of the logarithm is above 10 and below the largest double.
    [Fact]
    public void LogBetween_ReachesBothBoundsExactly()
    {
        var space = Ga().AsParameterSpace().VaryBy("MutationRate", ParameterDomain.LogBetween(10.0, double.MaxValue));
        var reals = space.SearchSpace.SearchSpace1;

        space.Decode(new CompositeGenotype<RealVector, IntegerVector>(reals.Minimum, new IntegerVector(Enumerable.Empty<int>()))).MutationRate.ShouldBe(10.0);
        space.Decode(new CompositeGenotype<RealVector, IntegerVector>(reals.Maximum, new IntegerVector(Enumerable.Empty<int>()))).MutationRate.ShouldBe(double.MaxValue);
    }

    [Fact]
    public void LogBetween_SearchesOrdersOfMagnitudeEvenly()
    {
        var space = Ga().AsParameterSpace()
            .VaryBy("PopulationSize", ParameterDomain.LogBetween(1, 100))
            .VaryBy("Mutator.MutationStrength", ParameterDomain.LogBetween(0.01, 1.0));
        var minimum = space.SearchSpace.SearchSpace1.Minimum;
        var maximum = space.SearchSpace.SearchSpace1.Maximum;

        var lowest = Decode(minimum);
        var middle = Decode((minimum + maximum) / 2.0);
        var highest = Decode(maximum);

        lowest.PopulationSize.ShouldBe(1);
        middle.PopulationSize.ShouldBe(7);
        highest.PopulationSize.ShouldBe(100);
        Strength(lowest).ShouldBe(0.01, 1e-12);
        Strength(middle).ShouldBe(0.1, 1e-12);
        Strength(highest).ShouldBe(1.0, 1e-12);

        GeneticAlgorithm<RealVector> Decode(RealVector reals)
        {
            return space.Decode(new CompositeGenotype<RealVector, IntegerVector>(reals, new IntegerVector(Enumerable.Empty<int>())));
        }

        static double Strength(GeneticAlgorithm<RealVector> algorithm) => ((GaussianMutator)algorithm.Mutator).MutationStrength;
    }

    [Fact]
    public void OneOf_SearchesTheListedNumbers()
    {
        var space = Ga().AsParameterSpace().VaryBy("Selector.TournamentSize", ParameterDomain.OneOf(2, 3, 5, 8));

        var algorithm = space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([2])));

        space.SearchSpace.SearchSpace2.Maximum.ShouldBe(new IntegerVector([3]));
        algorithm.Selector.ShouldBe(new TournamentSelector<RealVector>(5));
    }

    [Fact]
    public void SpacesOverTheSameDomainsAreEqual()
    {
        var space = Ga().AsParameterSpace();

        space.VaryBy("Elites", ParameterDomain.OneOf(1, 2)).ShouldBe(space.VaryBy("Elites", ParameterDomain.OneOf(1, 2)));
        space.VaryBy("Elites", ParameterDomain.Between(1, 2)).ShouldNotBe(space.VaryBy("Elites", ParameterDomain.OneOf(1, 2)));
    }

    [Fact]
    public void VaryBy_RejectsAnUnknownPathAndValuesOfAnotherType()
    {
        Should.Throw<ArgumentException>(() => Ga().AsParameterSpace().VaryBy("Selector.Size", ParameterDomain.Between(1, 2))).Message.ShouldContain("does not name a parameter");
        Should.Throw<ArgumentException>(() => Ga().AsParameterSpace().VaryBy("PopulationSize", ParameterDomain.Between(0.5, 1.5))).Message.ShouldContain("'PopulationSize' is declared as Int32; state bounds of that type");
        Should.Throw<ArgumentException>(() => Ga().AsParameterSpace().VaryBy("MaximumGenerations", ParameterDomain.Between(0.5, 1.5))).Message.ShouldContain("'MaximumGenerations' is declared as Int32; state bounds of that type");
        Should.Throw<ArgumentException>(() => Ga().AsParameterSpace().VaryBy("Mutator", ParameterDomain.Between(1, 2))).Message.ShouldContain("list its values with ParameterDomain.OneOf");
        Should.Throw<ArgumentException>(() => Ga().AsParameterSpace().VaryBy("Mutator", ParameterDomain.OneOf("gaussian"))).Message.ShouldContain("Mutator");
        Should.Throw<ArgumentException>(() => Ga().AsParameterSpace().VaryBy(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), ParameterDomain.Between(0.5, 1.5)))
            .Message.ShouldContain("'Selector.TournamentSize' is declared as Int32; state bounds of that type");
    }

    // A descriptor of the same name is still another parameter, as it is for a composed path.
    [Fact]
    public void VaryBy_RejectsADescriptorThePrototypeDoesNotDeclare()
    {
        var undeclared = new Parameter<GeneticAlgorithm<RealVector>, int>("PopulationSize", static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

        Should.Throw<ArgumentException>(() => Ga().AsParameterSpace().VaryBy(undeclared, ParameterDomain.Between(1, 100))).Message.ShouldContain("names a PopulationSize descriptor that GeneticAlgorithm<RealVector> at the root does not declare");
        Ga().AsParameterSpace().VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, ParameterDomain.Between(1, 100)).Paths.ShouldBe(["PopulationSize"]);
    }

    [Fact]
    public void ParameterDomain_RejectBoundsThatHoldNoValue()
    {
        Should.Throw<ArgumentException>(() => ParameterDomain.Between(double.NaN, 1.0)).ParamName.ShouldBe("minimum");
        Should.Throw<ArgumentException>(() => ParameterDomain.Between(0.0, double.NaN)).ParamName.ShouldBe("maximum");
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.Between(0.5, 0.1));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.Between(8, 2));
        Should.Throw<ArgumentException>(() => ParameterDomain.OneOf<int>());
    }

    [Fact]
    public void LogBetween_RejectsBoundsWithoutALogarithm()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.LogBetween(0, 10));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.LogBetween(0.0, 1.0));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.LogBetween(double.NaN, 1.0));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.LogBetween(0.1, double.PositiveInfinity));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.LogBetween(0.1, double.NaN));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterDomain.LogBetween(0.5, 0.1));
    }
}
