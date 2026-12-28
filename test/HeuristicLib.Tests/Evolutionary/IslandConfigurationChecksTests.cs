using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

// The settings the island genetic algorithm rejects. Every rejected value stands next to its accepted neighbor.
public sealed class IslandConfigurationChecksTests
{
    private static readonly TestFunctionProblem SingleObjectiveProblem = new(new SphereFunction(dimension: 3));
    private static readonly MultiObjectiveTestFunctionProblem MultiObjectiveProblem = new(new Zdt1(dimension: 3));

    private static readonly IslandGeneticAlgorithm<RealVector> Islands = new()
    {
        NumberOfIslands = 1,
        IslandSize = 1,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(0.1, 0.1)
    };

    // Nothing here ranks candidates by a total order.
    private static readonly IslandGeneticAlgorithm<RealVector> WithoutOrder = Islands with
    {
        Elites = 0,
        Selector = new RandomSelector<RealVector>(),
        EmigrantSelector = new RandomSelector<RealVector>(),
        ImmigrantReplacer = new ElitismReplacer<RealVector>(0)
    };

    [Fact]
    public void ASettingWithoutAPopulation_IsReported()
    {
        Islands.Validate(SingleObjectiveProblem).Diagnostics.ShouldBeEmpty();
        (Islands with { NumberOfIslands = 0 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("NumberOfIslands");
        (Islands with { NumberOfIslands = -1 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("NumberOfIslands");
        (Islands with { IslandSize = 0 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("IslandSize");
    }

    // source: an island from 0 to below the 2 islands, which includes the receiving island itself.
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ATopologyThatNamesAMissingIsland_IsReported(int source, bool isValid)
    {
        var report = (Islands with { NumberOfIslands = 2, Topology = new SingleSourceTopology(source) }).Validate(SingleObjectiveProblem);

        report.Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(isValid ? [] : ["Topology"]);
    }

    // Only the last of the three islands names a source beyond them.
    [Fact]
    public void ATopologyThatNamesAMissingIslandForOneIsland_IsReported()
    {
        var report = (Islands with { NumberOfIslands = 3, Topology = new BeyondTheLastTopology() }).Validate(SingleObjectiveProblem);

        report.Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Topology");
    }

    [Fact]
    public void EliteAndDefaultMigrationOperators_NeedATotalOrder()
    {
        WithoutOrder.Validate(MultiObjectiveProblem).Diagnostics.ShouldBeEmpty();
        (WithoutOrder with { Elites = 1 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
        (WithoutOrder with { EmigrantSelector = Islands.EmigrantSelector }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("EmigrantSelector");
        (WithoutOrder with { ImmigrantReplacer = Islands.ImmigrantReplacer }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("ImmigrantReplacer");
    }

    private sealed record SingleSourceTopology(int Source) : MigrationTopology
    {
        public override IReadOnlyList<int> GetSources(int island, int numberOfIslands) => [Source];
    }

    private sealed record BeyondTheLastTopology : MigrationTopology
    {
        public override IReadOnlyList<int> GetSources(int island, int numberOfIslands) => island == numberOfIslands - 1 ? [numberOfIslands] : [];
    }
}
