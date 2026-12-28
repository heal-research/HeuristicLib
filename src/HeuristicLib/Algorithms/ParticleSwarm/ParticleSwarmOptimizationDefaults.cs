using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.ParticleSwarm;

/// <summary>The starting points a particle swarm uses for settings and operators the caller does not supply.</summary>
/// <remarks>
/// The swarm size, inertia and attractions are those of standard particle swarm optimization 2011, given by Clerc (2012),
/// Standard Particle Swarm Optimisation, HAL hal-00764996.
/// </remarks>
public static class ParticleSwarmOptimizationDefaults
{
    public const int SwarmSize = 40;

    /// <summary>1 / (2 ln 2)</summary>
    public const double Inertia = 0.7213475204444817;

    /// <summary>1/2 + ln 2, for the personal and the social attraction.</summary>
    public const double Attraction = 1.1931471805599454;

    public const VelocityUpdate VelocityUpdate = ParticleSwarm.VelocityUpdate.Spherical;

    public const BoundHandling BoundHandling = ParticleSwarm.BoundHandling.TurnBack;

    /// <summary>
    /// The iteration limit a particle swarm takes when the caller sets none. A run that should end on a terminator alone
    /// states that by setting the limit to <see langword="null"/>.
    /// </summary>
    public const int MaximumIterations = 1000;

    public static SwarmTopology Topology { get; } = new RandomSwarmTopology();

    public static IOperator<Creation, RealVector> Creator() => new UniformDistributedCreator();

    public static IOperator<Evaluation, RealVector> Evaluator() => new ProblemEvaluator<RealVector>();
}
