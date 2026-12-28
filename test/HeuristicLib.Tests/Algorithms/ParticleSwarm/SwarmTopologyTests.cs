namespace HEAL.HeuristicLib.Tests.ParticleSwarm;

public class SwarmTopologyTests
{
    [Fact]
    public void Global_ConnectsAllParticles()
    {
        Connect(new GlobalSwarmTopology(), 3).ShouldBe([[0, 1, 2], [0, 1, 2], [0, 1, 2]]);
    }

    // neighborsPerSide: nobody for values <= 0; that many on each side up to half the swarm; the whole swarm from there on.
    [Theory]
    [InlineData(int.MinValue, 5, new[] { 0 })]
    [InlineData(0, 5, new[] { 0 })]
    [InlineData(1, 5, new[] { 0, 1, 4 })]
    [InlineData(2, 6, new[] { 0, 1, 2, 4, 5 })]
    [InlineData(2, 5, new[] { 0, 1, 2, 3, 4 })]
    [InlineData(3, 6, new[] { 0, 1, 2, 3, 4, 5 })]
    [InlineData(int.MaxValue, 6, new[] { 0, 1, 2, 3, 4, 5 })]
    [InlineData(1, 1, new[] { 0 })]
    [InlineData(1, 2, new[] { 0, 1 })]
    public void Ring_ConnectsTheNearestNeighborsOnBothSides(int neighborsPerSide, int swarmSize, int[] informantsOfTheFirst)
    {
        var informants = Connect(new RingSwarmTopology { NeighborsPerSide = neighborsPerSide }, swarmSize);

        informants.Length.ShouldBe(swarmSize);
        for (var particle = 0; particle < swarmSize; particle++)
            informants[particle].ShouldBe(informantsOfTheFirst.Select(informant => (informant + particle) % swarmSize), ignoreOrder: true);
    }

    [Fact]
    public void Random_LetsEveryParticleInformAFewOthers()
    {
        var informants = Connect(new RandomSwarmTopology(), 40);

        informants.Length.ShouldBe(40);
        informants.ShouldAllBe(list => list.Distinct().Count() == list.Length);
        var informed = informants.SelectMany(list => list).CountBy(informant => informant).ToArray();
        informed.Length.ShouldBe(40);
        informed.Max(entry => entry.Value).ShouldBe(3);
        // Some particles have more informants than each one informs, and some have none.
        informants.Max(list => list.Length).ShouldBeGreaterThan(3);
        informants.Min(list => list.Length).ShouldBe(0);
    }

    // informedParticles: nobody for values <= 0.
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(0)]
    public void Random_ThatInformsNobody_LeavesEveryParticleOnItsOwn(int informedParticles)
    {
        Connect(new RandomSwarmTopology { InformedParticles = informedParticles }, 2).ShouldBe([[], []]);
    }

    private static int[][] Connect(SwarmTopology topology, int swarmSize)
    {
        return [.. topology.Connect(swarmSize, RandomNumberGenerator.Create(1)).Select(informants => informants.ToArray())];
    }
}
