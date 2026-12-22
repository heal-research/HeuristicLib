using HEAL.HeuristicLib.Analysis.GenealogyAnalysis;

namespace HEAL.HeuristicLib.Tests.Analysis;

/// <summary>
/// Covers what the accumulators behind the experimental analyzers collect. They are mutable and read once a run has
/// finished, so these tests drive them directly rather than through a run.
/// </summary>
public class AccumulatorTests
{
    private static readonly ObjectiveDirections TwoMinimized =
        new([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], totalOrderComparer: null);

    [Fact]
    public void AParetoFront_KeepsWhatIsNotDominated()
    {
        var front = new ParetoFront<int>(new ObjectiveVector(9, 9), TwoMinimized);

        front.AddPoints([new EvaluatedCandidate<int>(1, new ObjectiveVector(1, 4))]).ShouldBeTrue();
        front.AddPoints([new EvaluatedCandidate<int>(2, new ObjectiveVector(4, 1))]).ShouldBeTrue();

        // Dominated by both of the above, so the front does not move.
        front.AddPoints([new EvaluatedCandidate<int>(3, new ObjectiveVector(8, 8))]).ShouldBeFalse();

        front.Points.Select(evaluated => evaluated.Candidate).ShouldBe([1, 2], ignoreOrder: true);
        front.Count.ShouldBe(2);
    }

    [Fact]
    public void AGenealogyGraph_RecordsDescentInBothDirections()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([1, 2]);
        graph.AddConnection([1, 2], 3);
        graph.SetAsNewGeneration([3]);
        graph.AddConnection([3], 5);

        var root = graph.Generation(1).Single(node => node.Value == 1);
        var leaf = graph.Generation(2).Single(node => node.Value == 5);

        root.Descendants().Select(node => node.Value).ShouldContain(5);
        leaf.Ancestors().Select(node => node.Value).ShouldBe([3, 3, 1, 2], ignoreOrder: true);
        root.Children.Single().Value.ShouldBe(3);
        leaf.Parents.Single().Value.ShouldBe(3);
    }

    [Fact]
    public void AGenealogyGraph_MergesAnOffspringEqualToAnEarlierOneOfTheSameGeneration()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([1, 2, 4]);
        graph.AddConnection([1, 2], 3);
        graph.AddConnection([1, 2], 3);
        graph.AddConnection([2, 4], 3);

        var offspring = graph.CurrentGeneration.Single(node => node.Value == 3);
        offspring.Parents.Select(node => node.Value).ShouldBe([1, 2, 4], ignoreOrder: true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AGenealogyGraph_PreservesAncestryAndRanksInEitherObservationOrder(bool shallowParentFirst)
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([1, 2]);
        graph.AddConnection([2], 4);
        graph.AddConnection([shallowParentFirst ? 1 : 4], 3);
        // The direct path reaches 6 first, but the longer path through 5 determines its layer.
        graph.AddConnection([3], 6);
        graph.AddConnection([3], 5);
        graph.AddConnection([5], 6);
        graph.AddConnection([shallowParentFirst ? 4 : 1], 3);

        var nodes = graph.CurrentGeneration.ToDictionary(node => node.Value);
        nodes[3].Parents.Select(node => node.Value).ShouldBe([1, 4], ignoreOrder: true);
        nodes[5].Ancestors().Select(node => node.Value).ShouldBe([1, 2, 3, 4], ignoreOrder: true);
        nodes[3].Layer.ShouldBe(2);
        nodes[5].Layer.ShouldBe(3);
        nodes[6].Layer.ShouldBe(4);

        graph.SetAsNewGeneration([5, 3]);
        graph.AverageDescendantRanksOfPreviousGeneration().ShouldBe([0.5, 0.5]);
    }

    // Equal survivors are one node, ranked by the best of their positions. The other positions stay unused.
    [Fact]
    public void AGenealogyGraph_RanksEqualSurvivorsByTheirBestPosition()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([1]);
        graph.AddConnection([1], 2);
        graph.AddConnection([1], 3);

        graph.SetAsNewGeneration([2, 2, 3]);

        graph.CurrentGeneration.ToDictionary(node => node.Value, node => node.Rank)
            .ShouldBe(new Dictionary<int, int> { [2] = 0, [3] = 2 }, ignoreOrder: true);
        graph.Generation(1).Single(node => node.Value == 2).Children.ShouldBe(graph.CurrentGeneration.Where(node => node.Value == 2));
        graph.AverageDescendantRanksOfPreviousGeneration().ShouldBe([1.0]);
    }

    [Fact]
    public void AGenealogyGraph_SkipsCyclesAndLinksIntoStartingSurvivors()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([1, 4]);
        graph.AddConnection([1], 2);
        graph.AddConnection([2], 3);

        // 2 is already an ancestor of 3, and 1 is a survivor the generation started with.
        graph.AddConnection([3], 2);
        graph.AddConnection([4], 1);

        var generation = graph.CurrentGeneration.ToDictionary(node => node.Value);
        generation[2].Parents.Select(node => node.Value).ShouldBe([1]);
        generation[1].Parents.ShouldBeEmpty();
        generation[3].Descendants().ShouldBeEmpty();
    }

    [Fact]
    public void AGenealogyGraph_ClosesOneGenerationPerSurvivingPopulation()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([1, 2]);
        graph.AddConnection([1, 2], 3);

        // The offspring joins the generation its parents are in, and the next call closes it.
        graph.GenerationCount.ShouldBe(2);
        graph.CurrentGeneration.Count.ShouldBe(3);

        graph.SetAsNewGeneration([3]);
        graph.GenerationCount.ShouldBe(3);
        graph.CurrentGeneration.Single().Value.ShouldBe(3);
    }

    [Fact]
    public void AGenealogyGraph_RendersEveryGenerationItHolds()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([1, 2]);
        graph.AddConnection([1, 2], 3);
        graph.SetAsNewGeneration([3]);

        var dot = graph.ToGraphViz();

        dot.ShouldStartWith("digraph G {");
        dot.ShouldContain("label=\"Generation 1\"");
        dot.ShouldContain("label=\"Generation 2\"");
    }
}
