namespace HEAL.HeuristicLib.ParticleSwarm;

/// <summary>What happens to a particle whose move would leave the bounds. Each variable is handled on its own.</summary>
public enum BoundHandling
{
    /// <summary>The particle stops at the bound and turns back with half its speed.</summary>
    /// <remarks>
    /// Described for standard particle swarm optimization 2011 by Clerc (2012), Standard Particle Swarm Optimisation, HAL
    /// hal-00764996.
    /// </remarks>
    TurnBack,

    /// <summary>The bound acts as a mirror for the position and the velocity.</summary>
    /// <remarks>
    /// Reflecting the position is one of the rules compared by Helwig, Branke and Mostaghim (2013), Experimental Analysis of
    /// Bound Handling Techniques in Particle Swarm Optimization, IEEE Transactions on Evolutionary Computation 17(2).
    /// Mirroring the velocity as well is a choice of this library.
    /// </remarks>
    Reflect
}
