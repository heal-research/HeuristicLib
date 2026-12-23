using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Algorithms;

// The settings the experimental genetic algorithms reject. Every rejected value stands next to its accepted neighbor.
public class EvolutionaryConfigurationChecksTests
{
    private static readonly TestFunctionProblem SingleObjectiveProblem = new(new SphereFunction(dimension: 3));
    private static readonly MultiObjectiveTestFunctionProblem MultiObjectiveProblem = new(new Zdt1(dimension: 3));

    private static readonly AlpsGeneticAlgorithm<RealVector> Alps = new()
    {
        LayerSize = 1,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(0.1, 0.1),
        MutationRate = 0.5,
        Selector = new RandomSelector<AgedCandidate<RealVector>>()
    };

    private static readonly OpenEndedRelevantAllelesPreservingGeneticAlgorithm<RealVector> OpenEnded = new()
    {
        PopulationSize = 1,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(0.1, 0.1),
        Selector = new RandomSelector<RealVector>(),
        MaxEffort = 0
    };

    [Fact]
    public void ASettingThatCannotRun_IsReported()
    {
        Alps.Validate(SingleObjectiveProblem).Diagnostics.ShouldBeEmpty();
        OpenEnded.Validate(SingleObjectiveProblem).Diagnostics.ShouldBeEmpty();

        (Alps with { LayerSize = 0 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("LayerSize");
        (OpenEnded with { PopulationSize = 0 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("PopulationSize");
        (OpenEnded with { MaxEffort = -1 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("MaxEffort");
    }

    [Fact]
    public void Elites_NeedATotalOrder()
    {
        (OpenEnded with { Elites = 0 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();

        (OpenEnded with { Elites = 0.0 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();
        (OpenEnded with { Elites = double.Epsilon }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
        (OpenEnded with { Elites = 1 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
    }

    // Members that move to the next layer compete for its places, also without elites.
    [Fact]
    public void Alps_NeedsATotalOrderForElitesOrSeveralLayers()
    {
        (Alps with { Elites = 0, NumberOfLayers = 1 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();

        (Alps with { Elites = 0.0, NumberOfLayers = 1 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();
        (Alps with { Elites = double.Epsilon, NumberOfLayers = 1 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
        (Alps with { Elites = 1, NumberOfLayers = 1 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
        (Alps with { Elites = 0, NumberOfLayers = 2 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("NumberOfLayers");
        (Alps with { Elites = 0, NumberOfLayers = null }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("NumberOfLayers");
        (Alps with { Elites = 1, NumberOfLayers = 2 }).Validate(MultiObjectiveProblem).Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(["Elites", "NumberOfLayers"]);
    }

    // A weight that is not finite gives no inherited age.
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Alps_RejectsAnAgeInheritanceThatIsNotFinite(double ageInheritance)
    {
        (Alps with { AgeInheritance = ageInheritance }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("AgeInheritance");
    }

    // The selector is checked over aged candidates whose search space holds the problem's, here of length 3.
    [Fact]
    public void AlpsSelector_UsesThePublicAgedSearchSpaceInterface()
    {
        var algorithm = Alps with { Selector = new LengthSelector(Length: 3), MaximumGenerations = 2 };

        algorithm.Validate(SingleObjectiveProblem).Diagnostics.ShouldBeEmpty();
        algorithm.RunToCompletion(SingleObjectiveProblem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken).Population.Candidates.ShouldHaveSingleItem();

        (Alps with { Selector = new LengthSelector(Length: 2) }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Selector");
    }

    // Requires the problem's real vectors to have the given length.
    private sealed record LengthSelector(int Length) : StatelessSelector<AgedCandidate<RealVector>, ISearchSpace<AgedCandidate<RealVector>>>
    {
        protected override void Validate(ValidationContext context)
        {
            base.Validate(context);
            var origin = new AgedCandidate<RealVector>(RealVector.Create(Enumerable.Repeat(0.0, Length)), BirthGeneration: 0);
            context.Require(context.SearchSpace is ISearchSpace<AgedCandidate<RealVector>> space && space.Contains(origin), $"needs to contain the origin of dimension {Length}");
        }

        public override IReadOnlyList<EvaluatedCandidate<AgedCandidate<RealVector>>> Select(IReadOnlyList<EvaluatedCandidate<AgedCandidate<RealVector>>> population,
            ObjectiveDirections objective, int count, IRandomNumberGenerator random, ISearchSpace<AgedCandidate<RealVector>> searchSpace)
        {
            population.ShouldAllBe(member => searchSpace.Contains(member.Candidate));
            return [.. Enumerable.Range(0, count).Select(index => population[index % population.Count])];
        }
    }
}
