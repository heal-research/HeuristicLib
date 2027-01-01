using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.ParticleSwarm;

/// <summary>
/// Optimizes real vectors with a swarm of particles that move through the search space, drawn to the best positions that
/// they and their informants have visited (PSO).
/// </summary>
/// <remarks>
/// Introduced by Kennedy and Eberhart (1995), Particle Swarm Optimization, Proceedings of ICNN'95. The defaults follow
/// standard particle swarm optimization 2011, described by Clerc (2012), Standard Particle Swarm Optimisation, HAL
/// hal-00764996.
/// <para>
/// All particles move at the same time, so each iteration evaluates the whole swarm once. In the 2011 standard, they move
/// one after another in random order. A particle that knows no better position than its own best is drawn to that one only.
/// </para>
/// </remarks>
[Configuration("ParticleSwarmOptimization")]
public partial record ParticleSwarmOptimization
    : IterativeAlgorithm<ParticleSwarmOptimization, RealVector, BoundedRealVectorSearchSpace,
        IProblem<RealVector, BoundedRealVectorSearchSpace>, ParticleSwarmState>
{
    /// <summary>The number of particles. The expected value is positive.</summary>
    /// <remarks>A run that starts from a state keeps the particles of that state.</remarks>
    [Parameter]
    public int SwarmSize { get; init; } = ParticleSwarmOptimizationDefaults.SwarmSize;

    /// <summary>
    /// The share of its velocity that a particle keeps from one iteration to the next. The expected value is in
    /// <c>[0, 1)</c>.
    /// </summary>
    /// <remarks>
    /// The larger the share and the attractions, the later the particles come to rest. With the default attractions, they no
    /// longer do from about 0.9 on.
    /// </remarks>
    [Parameter]
    public double Inertia { get; init; } = ParticleSwarmOptimizationDefaults.Inertia;

    /// <summary>How strongly a particle is drawn to the best position it has visited. The expected value is not negative.</summary>
    /// <remarks>It multiplies the distance to that position. A negative value drives the particle away from it.</remarks>
    [Parameter]
    public double PersonalAttraction { get; init; } = ParticleSwarmOptimizationDefaults.Attraction;

    /// <summary>
    /// How strongly a particle is drawn to the best position its informants have visited. The expected value is not
    /// negative.
    /// </summary>
    /// <remarks>It multiplies the distance to that position. A negative value drives the particle away from it.</remarks>
    [Parameter]
    public double SocialAttraction { get; init; } = ParticleSwarmOptimizationDefaults.Attraction;

    /// <summary>Sets which particles tell each other the best positions they have visited.</summary>
    [Parameter]
    public SwarmTopology Topology { get; init; } = ParticleSwarmOptimizationDefaults.Topology;

    /// <summary>How the best positions a particle knows change its velocity.</summary>
    /// <remarks>
    /// With <see cref="VelocityUpdate.Spherical"/>, prefer links that change, as in <see cref="RandomSwarmTopology"/>. With
    /// fixed links, the swarm more often comes to rest away from an optimum.
    /// </remarks>
    [Parameter]
    public VelocityUpdate VelocityUpdate { get; init; } = ParticleSwarmOptimizationDefaults.VelocityUpdate;

    /// <summary>What happens to a particle whose move would leave the bounds of the search space.</summary>
    [Parameter]
    public BoundHandling BoundHandling { get; init; } = ParticleSwarmOptimizationDefaults.BoundHandling;

    /// <summary>
    /// The iteration limit, or <see langword="null"/> for no limit. The initial swarm counts as the first iteration. The
    /// expected value is positive.
    /// </summary>
    /// <remarks>A nonpositive limit completes before the initial swarm is produced.</remarks>
    [Parameter]
    public int? MaximumIterations { get; init; } = ParticleSwarmOptimizationDefaults.MaximumIterations;

    /// <summary>
    /// When due, evaluates the best positions of all particles again before the particles move. <see langword="null"/>
    /// disables reevaluation.
    /// </summary>
    /// <remarks>Without it, particles keep trusting qualities that a changing problem has outdated or that noise made too good.</remarks>
    [Parameter]
    public ITrigger? Reevaluation { get; init; }

    /// <summary>Creates the initial positions.</summary>
    [Parameter]
    public IOperator<Creation, RealVector> Creator { get; init; } = ParticleSwarmOptimizationDefaults.Creator();

    /// <summary>Evaluates the positions of the particles.</summary>
    [Parameter]
    public IOperator<Evaluation, RealVector> Evaluator { get; init; } = ParticleSwarmOptimizationDefaults.Evaluator();

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
        context.Require(SwarmSize > 0, SwarmSizeParameter, "must be positive");
        context.Require(double.IsFinite(Inertia), InertiaParameter, "must be finite");
        context.Require(double.IsFinite(PersonalAttraction), PersonalAttractionParameter, "must be finite");
        context.Require(double.IsFinite(SocialAttraction), SocialAttractionParameter, "must be finite");
        if (context.SearchSpace is BoundedRealVectorSearchSpace searchSpace)
        {
            context.Require(searchSpace.Length > 0, "needs at least one variable");
            context.Require(
                (searchSpace.Maximum - searchSpace.Minimum).All(double.IsFinite),
                "needs a finite distance between the bounds of every variable");
        }
    }

    protected override IterativeAlgorithmExecutor<ParticleSwarmState> CreateExecutor(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>,
            ParticleSwarmState> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        return new Executor(interceptor, evaluator, reevaluation, creator, this, scope.SearchSpace, scope.Problem.Objective);
    }

    private sealed class Executor(
        IInterceptionExecutor<ParticleSwarmState>? interceptor,
        IEvaluationExecutor<RealVector> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<RealVector> creator,
        ParticleSwarmOptimization settings,
        BoundedRealVectorSearchSpace searchSpace,
        ObjectiveDirections objective)
        : IterativeAlgorithmExecutor<ParticleSwarmState>(interceptor)
    {
        protected override bool HasCompleted(int yieldedStateCount, ParticleSwarmState? previousState) =>
            yieldedStateCount >= settings.MaximumIterations;

        protected override ParticleSwarmState ExecuteStep(ParticleSwarmState? previousState, IRandomNumberGenerator random)
        {
            return previousState is null ? CreateSwarm(random) : MoveSwarm(previousState, random);
        }

        private ParticleSwarmState CreateSwarm(IRandomNumberGenerator random)
        {
            var positions = creator.Create(settings.SwarmSize, random.Fork(nameof(Creator)));
            var evaluated = positions.ToEvaluated(evaluator.Evaluate(positions, random.Fork(nameof(Evaluator))));
            var velocityRandom = random.Fork("Velocity");
            return new()
            {
                // The first velocity alone would lead to a uniformly distributed position within the bounds.
                Particles = evaluated.Select(position => new Particle(
                    position, velocityRandom.NextRealVectorUniform(searchSpace) - position.Candidate, position)).ToValueArray(),
                Informants = settings.Topology.Connect(evaluated.Count, random.Fork(nameof(Topology)))
            };
        }

        private ParticleSwarmState MoveSwarm(ParticleSwarmState swarm, IRandomNumberGenerator random)
        {
            EnsureValid(swarm);
            var particles = swarm.Particles;
            if (reevaluation?.IsDue() == true)
            {
                var remembered = particles.Select(static particle => particle.PersonalBest.Candidate).ToArray();
                particles = particles.Zip(remembered.ToEvaluated(evaluator.Evaluate(remembered, random.Fork(nameof(Reevaluation)))),
                    static (particle, refreshed) => particle with { PersonalBest = refreshed }).ToValueArray();
            }

            var moveRandom = random.Fork("Move");
            var moves = particles.Select((particle, i) =>
            {
                var informants = swarm.Informants[i].Select(informant => particles[informant]);
                return Move(particle, FindBest(informants, particle.PersonalBest), moveRandom.Fork(i));
            }).ToArray();
            var positions = moves.Select(static move => move.Position).ToArray();
            var evaluated = positions.ToEvaluated(evaluator.Evaluate(positions, random.Fork(nameof(Evaluator))));
            var moved = particles
                .Select((particle, i) => new Particle(evaluated[i], moves[i].Velocity, SelectBetter(particle.PersonalBest, evaluated[i])))
                .ToValueArray();

            var previousBest = FindBest(particles, particles[0].PersonalBest);
            var reconnects = settings.Topology.ReconnectsWithoutImprovement && ReferenceEquals(FindBest(moved, previousBest), previousBest);
            return new()
            {
                Particles = moved,
                Informants = reconnects ? settings.Topology.Connect(moved.Count, random.Fork(nameof(Topology))) : swarm.Informants
            };
        }

        // The particles and links come from outside when a run starts from a state, an interceptor replaces them, or the
        // topology is not one of the library.
        private void EnsureValid(ParticleSwarmState swarm)
        {
            var count = swarm.Particles.Count;
            if (count == 0 || swarm.Informants.Count != count
                || swarm.Informants.Any(informants => informants.Any(informant => informant < 0 || informant >= count)))
                throw new InvalidOperationException(
                    "The swarm needs at least one particle, and a list of informants for each particle that holds only indices of "
                    + $"particles. It has {count} particles and {swarm.Informants.Count} lists. "
                    + "Check the topology, the interceptor and the initial state.");
            if (swarm.Particles.Any(particle => !searchSpace.Contains(particle.Current.Candidate)
                || !searchSpace.Contains(particle.PersonalBest.Candidate)
                || particle.Velocity.Count != searchSpace.Length || !particle.Velocity.All(double.IsFinite)))
                throw new InvalidOperationException(
                    "The swarm has a particle with a position outside the search space, or a velocity that does not consist of "
                    + $"{searchSpace.Length} finite values.");
        }

        // Returns the given best position itself unless a particle remembers a better one.
        private EvaluatedCandidate<RealVector> FindBest(IEnumerable<Particle> particles, EvaluatedCandidate<RealVector> best)
        {
            return particles.Select(static particle => particle.PersonalBest).Aggregate(best, SelectBetter);
        }

        private EvaluatedCandidate<RealVector> SelectBetter(EvaluatedCandidate<RealVector> best, EvaluatedCandidate<RealVector> challenger)
        {
            return challenger.ObjectiveVector.IsBetterThan(best.ObjectiveVector, objective) ? challenger : best;
        }

        private (RealVector Position, RealVector Velocity) Move(
            Particle particle, EvaluatedCandidate<RealVector> informantsBest, IRandomNumberGenerator random)
        {
            var position = particle.Current.Candidate;
            var toPersonalBest = settings.PersonalAttraction * (particle.PersonalBest.Candidate - position);
            var toInformantsBest = ReferenceEquals(informantsBest, particle.PersonalBest)
                ? null
                : settings.SocialAttraction * (informantsBest.Candidate - position);
            var pull = settings.VelocityUpdate == VelocityUpdate.Spherical
                ? DrawFromSphere(toPersonalBest, toInformantsBest, random)
                : WeightByVariable(toPersonalBest, toInformantsBest, random);

            var velocity = (settings.Inertia * particle.Velocity) + pull;
            var moves = velocity
                .Select((speed, i) => MoveInside(position[i], speed, searchSpace.GetMinimum(i), searchSpace.GetMaximum(i)))
                .ToArray();
            return (new(moves.Select(static move => move.Position)), new(moves.Select(static move => move.Velocity)));
        }

        private static RealVector DrawFromSphere(RealVector toPersonalBest, RealVector? toInformantsBest, IRandomNumberGenerator random)
        {
            var toCenter = toInformantsBest is null ? toPersonalBest / 2 : (toPersonalBest + toInformantsBest) / 3;
            var direction = new RealVector(random.NextNormals(toCenter.Count));
            return toCenter + (random.NextDouble() * toCenter.Norm() / direction.Norm() * direction);
        }

        private static RealVector WeightByVariable(RealVector toPersonalBest, RealVector? toInformantsBest, IRandomNumberGenerator random)
        {
            var pull = new RealVector(random.NextDoubles(toPersonalBest.Count)) * toPersonalBest;
            return toInformantsBest is null ? pull : pull + (new RealVector(random.NextDoubles(pull.Count)) * toInformantsBest);
        }

        private (double Position, double Velocity) MoveInside(double position, double velocity, double minimum, double maximum)
        {
            var target = position + velocity;
            if (target >= minimum && target <= maximum)
                return (target, velocity);
            // Only extreme settings or bounds overflow. The particle then waits for the next pull.
            if (!double.IsFinite(target) || minimum >= maximum)
                return (position, 0);
            if (settings.BoundHandling == BoundHandling.TurnBack)
                return (Math.Clamp(target, minimum, maximum), -velocity / 2);

            // A fast particle can be mirrored more than once. Half the values keep the double width of wide bounds finite.
            var offset = Math.IEEERemainder((target / 2) - (minimum / 2), maximum - minimum);
            return (Math.Clamp(minimum + (2 * Math.Abs(offset)), minimum, maximum), offset < 0 ? -velocity : velocity);
        }
    }
}
