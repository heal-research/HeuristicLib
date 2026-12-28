using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.ParticleSwarm;

/// <summary>The particles of a <see cref="ParticleSwarmOptimization"/> after one iteration, and the links between them.</summary>
/// <remarks>
/// Besides random numbers and a reevaluation trigger, the next iteration depends only on this state, so a run that
/// receives it as its initial state continues the search. An interceptor steers the swarm by replacing
/// <see cref="Particles"/> or <see cref="Informants"/>.
/// </remarks>
public record ParticleSwarmState : SearchState, IPopulationState<RealVector>
{
    /// <summary>The particles. A particle keeps its position in this list during a run.</summary>
    public required ValueArray<Particle> Particles { get; init; }

    /// <summary>For each particle, the indices of the particles that tell it the best position they have visited.</summary>
    /// <remarks>Every particle also knows its own best position, whether or not it is listed here.</remarks>
    public required ValueArray<ValueArray<int>> Informants { get; init; }

    /// <summary>The current positions of the particles. Each read builds a new population.</summary>
    /// <remarks>
    /// Analyzers and terminators that read a population see these. Particles leave good positions again, so the best
    /// position the swarm has found is often only in <see cref="PersonalBests"/>.
    /// </remarks>
    public Population<RealVector> Population => HEAL.HeuristicLib.Population.From(Particles.Select(static particle => particle.Current));

    /// <summary>The best position each particle has visited. Each read builds a new population.</summary>
    public Population<RealVector> PersonalBests =>
        HEAL.HeuristicLib.Population.From(Particles.Select(static particle => particle.PersonalBest));
}

/// <summary>A particle of a <see cref="ParticleSwarmState"/>.</summary>
/// <param name="Current">The current position and its quality.</param>
/// <param name="Velocity">
/// The last move of the particle, or what is left of it after the particle reached a bound. Random in the initial swarm.
/// </param>
/// <param name="PersonalBest">The best position the particle has visited and its quality.</param>
public sealed record Particle(EvaluatedCandidate<RealVector> Current, RealVector Velocity, EvaluatedCandidate<RealVector> PersonalBest);
