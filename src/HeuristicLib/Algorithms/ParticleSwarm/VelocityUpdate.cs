namespace HEAL.HeuristicLib.ParticleSwarm;

/// <summary>How the best positions a particle knows change its velocity.</summary>
public enum VelocityUpdate
{
    /// <summary>
    /// The particle is drawn to a random point of a sphere around the center of its position and the points it is attracted
    /// to. The search does not depend on the directions of the coordinate axes.
    /// </summary>
    /// <remarks>
    /// Described for standard particle swarm optimization 2011 by Clerc (2012), Standard Particle Swarm Optimisation, HAL
    /// hal-00764996. The sphere is equally wide in every variable, so variables with much wider bounds than others dominate
    /// the search. Scale the variables to similar ranges in that case, or use <see cref="Componentwise"/>.
    /// </remarks>
    Spherical,

    /// <summary>Each attraction is multiplied by a separate random factor in <c>[0, 1)</c> for every variable.</summary>
    /// <remarks>
    /// Described by Shi and Eberhart (1998), A Modified Particle Swarm Optimizer, Proceedings of the IEEE International
    /// Conference on Evolutionary Computation. It treats every variable on its own, which helps on separable problems and
    /// hurts when variables depend on each other. A particle that knows no better position than its own best is drawn to that
    /// one only, while the paper adds both attractions.
    /// </remarks>
    Componentwise
}
