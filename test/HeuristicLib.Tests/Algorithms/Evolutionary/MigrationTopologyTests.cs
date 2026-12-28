namespace HEAL.HeuristicLib.Tests.Evolutionary;

public sealed class MigrationTopologyTests
{
    [Theory]
    [InlineData(1, new[] { "" })]
    [InlineData(2, new[] { "1", "0" })]
    [InlineData(4, new[] { "3", "0", "1", "2" })]
    public void Ring_ReceivesFromTheIslandBefore(int numberOfIslands, string[] expectedSources)
    {
        SourcesOfEachIsland(MigrationTopology.Ring, numberOfIslands).ShouldBe(expectedSources);
    }

    [Theory]
    [InlineData(1, new[] { "" })]
    [InlineData(2, new[] { "1", "0" })]
    [InlineData(4, new[] { "1 2 3", "0 2 3", "0 1 3", "0 1 2" })]
    public void FullyConnected_ReceivesFromEveryOtherIsland(int numberOfIslands, string[] expectedSources)
    {
        SourcesOfEachIsland(MigrationTopology.FullyConnected, numberOfIslands).ShouldBe(expectedSources);
    }

    private static IEnumerable<string> SourcesOfEachIsland(MigrationTopology topology, int numberOfIslands)
    {
        return Enumerable.Range(0, numberOfIslands).Select(island => string.Join(' ', topology.GetSources(island, numberOfIslands)));
    }
}
