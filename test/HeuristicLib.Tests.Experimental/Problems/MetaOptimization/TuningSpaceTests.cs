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
            .Tune("MutationRate")
            .Tune("Selector.TournamentSize", 2, 8)
            .Tune<IOperator<Mutation, RealVector>>("Mutator", [Gaussian, Polynomial])
            .Tune("Mutator.MutationStrength", 0.01, 0.5);

        var searchSpace = space.SearchSpace;

        searchSpace.SearchSpace.Minimum.ShouldBe(new RealVector([0.0, 0.01]));
        searchSpace.SearchSpace.Maximum.ShouldBe(new RealVector([1.0, 0.5]));
        searchSpace.SearchSpace2.Minimum.ShouldBe(new IntegerVector([2, 0]));
        searchSpace.SearchSpace2.Maximum.ShouldBe(new IntegerVector([8, 1]));
        space.Paths.ShouldBe(["MutationRate", "Selector.TournamentSize", "Mutator", "Mutator.MutationStrength"]);
    }

    [Fact]
    public void Decode_SetsEachPathFromItsPositionInOrder()
    {
        var space = TuningSpace.For(Ga())
            .Tune("MutationRate")
            .Tune("Selector.TournamentSize", 2, 8)
            .Tune("Mutator.MutationStrength", 0.01, 0.5);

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
            .Tune("MutationRate")
            .Tune("Selector.TournamentSize", 2, 8)
            .Tune("Mutator.MutationStrength", 0.01, 0.5);
        var composed = TuningSpace.For(Ga())
            .Tune(GeneticAlgorithm<RealVector>.MutationRateParameter)
            .Tune(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), 2, 8)
            .Tune(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter), 0.01, 0.5);
        var genotype = new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.25, 0.4]), new IntegerVector([5]));

        composed.Paths.ShouldBe(byText.Paths);
        composed.SearchSpace.ShouldBe(byText.SearchSpace);
        composed.Decode(genotype).ShouldBe(byText.Decode(genotype));
    }

    [Fact]
    public void ANullableSettingTunesByPathAndByText()
    {
        var byText = TuningSpace.For(Ga()).Tune("MaximumGenerations", 1, 10);
        var composed = TuningSpace.For(Ga()).Tune(GeneticAlgorithm<RealVector>.MaximumGenerationsParameter, 1, 10);
        var genotype = new CompositeGenotype<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector([4]));

        composed.Decode(genotype).ShouldBe(Ga() with { MaximumGenerations = 4 });
        byText.Decode(genotype).ShouldBe(composed.Decode(genotype));
    }

    [Fact]
    public void Decode_ReportsAPathAnEarlierChoiceRemoved()
    {
        var space = TuningSpace.For(Ga())
            .Tune<IOperator<Mutation, RealVector>>("Mutator", [Gaussian, Polynomial])
            .Tune("Mutator.MutationStrength", 0.01, 0.5);

        Should.Throw<ArgumentException>(() => space.Decode(new CompositeGenotype<RealVector, IntegerVector>(new RealVector([0.1]), new IntegerVector([1]))))
            .Message.ShouldContain("Mutator.MutationStrength");
    }

    [Theory]
    [InlineData("Elites", "declares no range")]
    [InlineData("PopulationSize", "declares an open or non-numeric range")]
    [InlineData("Selector.Size", "does not name a parameter")]
    public void Tune_WithoutBounds_NeedsABoundedDeclaredRange(string path, string reason)
    {
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune(path)).Message.ShouldContain(reason);
    }

    [Fact]
    public void Tune_RejectsBoundsOrChoicesOfAnotherType()
    {
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("PopulationSize", 0.5, 1.5)).Message.ShouldContain("PopulationSize");
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("Mutator", ["gaussian"])).Message.ShouldContain("Mutator");
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune<int>("PopulationSize", []));
    }

    [Fact]
    public void Tune_RejectsInvalidBoundsAndNamesThePath()
    {
        Should.Throw<ArgumentException>(() => TuningSpace.For(Ga()).Tune("MutationRate", double.NaN, 1.0)).Message.ShouldContain("'MutationRate'");
        Should.Throw<ArgumentOutOfRangeException>(() => TuningSpace.For(Ga()).Tune("MutationRate", 0.5, 0.1)).Message.ShouldContain("'MutationRate'");
        Should.Throw<ArgumentOutOfRangeException>(() => TuningSpace.For(Ga()).Tune("Selector.TournamentSize", 8, 2)).Message.ShouldContain("'Selector.TournamentSize'");
    }
}
