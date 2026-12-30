using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.ParticleSwarm;

/// <summary>
/// Sets which particles of a <see cref="ParticleSwarmOptimization"/> tell each other the best positions they have visited.
/// </summary>
/// <remarks>
/// Derive from this record for a topology of your own. It is a configuration value, so it holds no run data. The links of
/// a run are in its <see cref="ParticleSwarmState"/>.
/// </remarks>
public abstract record SwarmTopology : IConfigurationNode
{
    /// <summary>Whether the swarm connects again after an iteration that did not improve its best position.</summary>
    public virtual bool ReconnectsWithoutImprovement => false;

    /// <summary>Returns the informants of every particle, as indices from zero to below <paramref name="swarmSize"/>.</summary>
    /// <remarks>A particle always knows its own best position, so it makes no difference whether its own index is listed.</remarks>
    public abstract ValueArray<ValueArray<int>> Connect(int swarmSize, IRandomNumberGenerator random);

    /// <inheritdoc/>
    public virtual IReadOnlyList<IParameter> GetParameters() => [];
}

/// <summary>Every particle informs every other one.</summary>
/// <remarks>
/// Described as the GBEST model by Eberhart and Kennedy (1995), A New Optimizer Using Particle Swarm Theory, Proceedings of
/// the Sixth International Symposium on Micro Machine and Human Science.
/// </remarks>
[Configuration("GlobalSwarmTopology")]
public sealed record GlobalSwarmTopology : SwarmTopology
{
    public override ValueArray<ValueArray<int>> Connect(int swarmSize, IRandomNumberGenerator random)
    {
        var everyone = Enumerable.Range(0, swarmSize).ToValueArray();
        return Enumerable.Repeat(everyone, swarmSize).ToValueArray();
    }
}

/// <summary>The particles form a ring, and each one is informed by its nearest neighbors on both sides.</summary>
/// <remarks>
/// Described as the LBEST model by Eberhart and Kennedy (1995), A New Optimizer Using Particle Swarm Theory, Proceedings of
/// the Sixth International Symposium on Micro Machine and Human Science.
/// </remarks>
[Configuration("RingSwarmTopology")]
public sealed record RingSwarmTopology : SwarmTopology
{
    /// <summary>The number of informants on each side of a particle. The expected value is positive.</summary>
    /// <remarks>Zero or less leaves every particle on its own. Half the swarm or more connects all particles.</remarks>
    public int NeighborsPerSide { get; init; } = 1;

    public static Parameter<RingSwarmTopology, int> NeighborsPerSideParameter { get; } =
        new(nameof(NeighborsPerSide), static topology => topology.NeighborsPerSide,
            static (topology, value) => topology with { NeighborsPerSide = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [NeighborsPerSideParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override ValueArray<ValueArray<int>> Connect(int swarmSize, IRandomNumberGenerator random)
    {
        var neighbors = Math.Clamp(NeighborsPerSide, 0, swarmSize / 2);
        return Enumerable.Range(0, swarmSize)
            .Select(particle => Enumerable.Range(particle - neighbors, (2 * neighbors) + 1)
                .Select(index => (index + swarmSize) % swarmSize)
                .Distinct()
                .ToValueArray())
            .ToValueArray();
    }
}

/// <summary>
/// Every particle informs a few random ones. New links are drawn after each iteration that did not improve the best
/// position of the swarm.
/// </summary>
/// <remarks>Described as the adaptive random topology by Clerc (2012), Standard Particle Swarm Optimisation, HAL hal-00764996.</remarks>
[Configuration("RandomSwarmTopology")]
public sealed record RandomSwarmTopology : SwarmTopology
{
    /// <summary>The number of particles that each particle informs. The expected value is positive.</summary>
    /// <remarks>
    /// They are drawn with repetition and can include the particle itself, so some particles inform fewer others. Zero or
    /// less leaves every particle on its own.
    /// </remarks>
    public int InformedParticles { get; init; } = 3;

    public static Parameter<RandomSwarmTopology, int> InformedParticlesParameter { get; } =
        new(nameof(InformedParticles), static topology => topology.InformedParticles,
            static (topology, value) => topology with { InformedParticles = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [InformedParticlesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override bool ReconnectsWithoutImprovement => true;

    public override ValueArray<ValueArray<int>> Connect(int swarmSize, IRandomNumberGenerator random)
    {
        var informantsByInformed = Enumerable.Range(0, swarmSize)
            .SelectMany(informant => random.NextInts(Math.Max(InformedParticles, 0), swarmSize)
                .Distinct()
                .Select(informed => (Informant: informant, Informed: informed)))
            .ToLookup(static link => link.Informed, static link => link.Informant);
        return Enumerable.Range(0, swarmSize).Select(particle => informantsByInformed[particle].ToValueArray()).ToValueArray();
    }
}
