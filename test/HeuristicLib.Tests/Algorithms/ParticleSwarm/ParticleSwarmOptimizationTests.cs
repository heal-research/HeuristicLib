using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.ParticleSwarm;

public class ParticleSwarmOptimizationTests
{
    private static readonly RealVector Still = new(0, 0, 0);
    private static readonly BoundedRealVectorSearchSpace Box = new(3, -5, 5);

    // The optimum is away from the center of the bounds, which attracts swarms by itself.
    private static readonly FuncProblem<RealVector, BoundedRealVectorSearchSpace> ShiftedSphere =
        Problem(static x => x.Sum(static value => (value - 1.7) * (value - 1.7)), Box);

    public static TheoryData<SwarmTopology, VelocityUpdate, BoundHandling> Variants =>
    [
        .. from topology in new SwarmTopology[] { new GlobalSwarmTopology(), new RingSwarmTopology(), new RandomSwarmTopology() }
           from update in Enum.GetValues<VelocityUpdate>()
           from bounds in Enum.GetValues<BoundHandling>()
           select new TheoryDataRow<SwarmTopology, VelocityUpdate, BoundHandling>(topology, update, bounds)
    ];

    [Theory]
    [MemberData(nameof(Variants))]
    public void Run_FindsAnOptimumInsideTheBoundsAndInACorner(SwarmTopology topology, VelocityUpdate update, BoundHandling bounds)
    {
        var algorithm = new ParticleSwarmOptimization { Topology = topology, VelocityUpdate = update, BoundHandling = bounds };
        // The optimum is the lower corner, and the bounds of the second variable leave it no choice.
        var corner = Problem(static x => x.Sum(), new(3, new RealVector(-1, 2, 5), new RealVector(1, 2, 9)));

        for (var seed = 0; seed < 5; seed++)
        {
            Best(Run(algorithm, ShiftedSphere, 300, seed)[^1]).ShouldBeLessThan(1e-6, $"seed {seed}");
            Best(Run(algorithm, corner, 300, seed)[^1]).ShouldBe(6, 1e-6, $"seed {seed}");
        }
    }

    [Fact]
    public void Run_WithDefaults_SolvesAFunctionWithManyLocalOptima()
    {
        for (var seed = 0; seed < 5; seed++)
            Best(Run(new ParticleSwarmOptimization(), new TestFunctionProblem(new RastriginFunction(3)), 1000, seed)[^1])
                .ShouldBeLessThan(1e-6, $"seed {seed}");
    }

    [Fact]
    public void Run_OfTheNegatedMaximizationProblem_IsTheSame()
    {
        var maximized = FuncProblem.Create(
            (RealVector x) => -x.Sum(static value => (value - 1.7) * (value - 1.7)), Box, SingleObjective.Maximize);

        Run(new ParticleSwarmOptimization(), maximized, 100).Select(state => state.Population.Candidates)
            .ShouldBe(Run(new ParticleSwarmOptimization(), ShiftedSphere, 100).Select(state => state.Population.Candidates));
    }

    // The weighted sum of the squared distances to 1 and 3 is smallest at their weighted mean.
    [Fact]
    public void Run_WithATotalOrderOfSeveralObjectives_FindsItsOptimum()
    {
        var problem = FuncProblem.Create(
            (RealVector x) => new ObjectiveVector(
                x.Sum(static value => (value - 1) * (value - 1)), x.Sum(static value => (value - 3) * (value - 3))),
            Box, MultiObjective.WeightedSum([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], [1.0, 3.0]));

        var state = Run(new ParticleSwarmOptimization(), problem, 300)[^1];

        var best = state.PersonalBests.EvaluatedCandidates
            .MinBy(static candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;
        best.Candidate.ShouldAllBe(value => Math.Abs(value - ((1 + (3 * 3)) / 4.0)) < 1e-3);
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void Run_OfASingleParticle_ImprovesItsBestPosition(SwarmTopology topology, VelocityUpdate update, BoundHandling bounds)
    {
        var algorithm = new ParticleSwarmOptimization
        {
            SwarmSize = 1,
            Topology = topology,
            VelocityUpdate = update,
            BoundHandling = bounds
        };

        var states = Run(algorithm, ShiftedSphere, 100);

        states.ShouldAllBe(state => state.Particles.Count == 1);
        states.Zip(states.Skip(1)).ShouldAllBe(pair => Best(pair.Second) <= Best(pair.First));
        Best(states[^1]).ShouldBeLessThan(Best(states[0]));
    }

    // The limit counts the initial swarm. A limit <= 0 yields nothing.
    [Theory]
    [InlineData(int.MinValue, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(null, 5)]
    public void Run_EndsAtTheIterationLimit(int? maximumIterations, int expectedStates)
    {
        Run(new ParticleSwarmOptimization { MaximumIterations = maximumIterations }, ShiftedSphere, 5).Length.ShouldBe(expectedStates);
    }

    [Fact]
    public void InitialSwarm_StartsAtTheCreatedPositionsWithVelocitiesThatStayInside()
    {
        var creator = new UniformDistributedCreator { Minimum = 2.0, Maximum = 3.0 };

        var swarm = Run(new ParticleSwarmOptimization { SwarmSize = 1000, Creator = creator }, ShiftedSphere, 1)[0];

        swarm.Particles.Count.ShouldBe(1000);
        swarm.Particles.ShouldAllBe(particle => particle.Current.Candidate.All(value => value >= 2 && value <= 3)
            && particle.PersonalBest == particle.Current);
        var targets = swarm.Particles.Select(particle => particle.Current.Candidate + particle.Velocity).ToArray();
        targets.ShouldAllBe(target => Box.Contains(target));
        targets.Average(target => target[0]).ShouldBe(0, 0.3);
        targets.Min(target => target[0]).ShouldBeLessThan(-4.9);
        targets.Max(target => target[0]).ShouldBeGreaterThan(4.9);
    }

    // Alone at its best position and without friction, a particle moves by its velocity between the bounds 0 and 12.
    [Theory]
    [InlineData(BoundHandling.TurnBack, 6, 12, 6)]
    [InlineData(BoundHandling.TurnBack, 8, 12, -4)]
    [InlineData(BoundHandling.TurnBack, -8, 0, 4)]
    [InlineData(BoundHandling.Reflect, 6, 12, 6)]
    [InlineData(BoundHandling.Reflect, 8, 10, -8)]
    [InlineData(BoundHandling.Reflect, -8, 2, 8)]
    [InlineData(BoundHandling.Reflect, 20, 2, 20)]
    [InlineData(BoundHandling.Reflect, 32, 10, -32)]
    public void AParticleThatReachesABound_TurnsBackOrIsReflected(
        BoundHandling bounds, double velocity, double expectedPosition, double expectedVelocity)
    {
        var problem = Problem(static _ => 0.0, new(1, 0, 12));
        var start = Swarm([new(At(problem, 6), new RealVector(velocity), At(problem, 6))], [[]]);

        var moved = Run(new ParticleSwarmOptimization { Inertia = 1, BoundHandling = bounds }, problem, 1, start: start)[0].Particles[0];

        (moved.Current.Candidate[0], moved.Velocity[0]).ShouldBe((expectedPosition, expectedVelocity));
    }

    [Fact]
    public void AParticleAtItsBestPosition_KeepsTheConfiguredShareOfItsVelocity()
    {
        var problem = Problem(static x => -x[0], new(1, 0, 100));
        var start = Swarm([new(At(problem, 10), new RealVector(8.0), At(problem, 10))], [[]]);

        var states = Run(new ParticleSwarmOptimization { Inertia = 0.5 }, problem, 3, start: start);

        states.Select(state => state.Particles[0].Current.Candidate[0]).ShouldBe([14, 16, 17]);
        states.Select(state => state.Particles[0].Velocity[0]).ShouldBe([4, 2, 1]);
    }

    // The particles stand at 0, remember 1 and are told about 3. The sphere has its center at the mean of the position and
    // the attraction points, and a random factor halves an attraction on average. An informant that is not better is ignored.
    [Theory]
    [InlineData(VelocityUpdate.Spherical, 3, (1.2 + (1.6 * 3)) / 3)]
    [InlineData(VelocityUpdate.Componentwise, 3, (1.2 + (1.6 * 3)) / 2)]
    [InlineData(VelocityUpdate.Spherical, -3, 1.2 / 2)]
    [InlineData(VelocityUpdate.Componentwise, -3, 1.2 / 2)]
    public void AParticle_IsDrawnToTheBestPositionsItKnows(VelocityUpdate update, double informantPosition, double expectedMean)
    {
        var problem = Problem(static x => x.Sum(static value => (value - 3) * (value - 3)), new(3, -100, 100));
        var waiting = new Particle(At(problem, 0, 0, 0), Still, At(problem, 1, 1, 1));
        var informant = At(problem, informantPosition, informantPosition, informantPosition);
        var start = Swarm(
            [new(informant, Still, informant), .. Enumerable.Repeat(waiting, 4000)], [.. Enumerable.Repeat(ValueArray.Create(0), 4001)]);

        var moved = Run(
            new ParticleSwarmOptimization { PersonalAttraction = 1.2, SocialAttraction = 1.6, VelocityUpdate = update },
            problem, 1, start: start)[0];

        moved.Population.Candidates.Skip(1).Average(position => position.Average()).ShouldBe(expectedMean, 0.05);
        moved.Population.Candidates.Distinct().Count().ShouldBe(4001);
    }

    [Fact]
    public void SphericalMoves_FillTheSphereAroundTheCenter()
    {
        var start = Swarm(
            Enumerable.Repeat(new Particle(At(ShiftedSphere, 0, 0, 0), Still, At(ShiftedSphere, 2, 1, 1)), 2000),
            Enumerable.Repeat(ValueArray.Create<int>(), 2000));

        var moved = Run(new ParticleSwarmOptimization { PersonalAttraction = 1 }, ShiftedSphere, 1, start: start)[0];

        var center = new RealVector(1, 0.5, 0.5);
        var distances = moved.Population.Candidates.Select(position => (position - center).Norm() / center.Norm()).ToArray();
        distances.ShouldAllBe(distance => distance <= 1 + 1e-9);
        distances.Average().ShouldBe(0.5, 0.03);
        distances.Max().ShouldBeGreaterThan(0.99);
    }

    // Either the particles remember the better position themselves, or the first particle tells them.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComponentwiseMoves_FillTheBoxUpToTheAttraction(bool remembered)
    {
        var origin = At(ShiftedSphere, 0, 0, 0);
        var better = At(ShiftedSphere, 2, 1, -1);
        var start = Swarm(
            [new(better, Still, better), .. Enumerable.Repeat(new Particle(origin, Still, remembered ? better : origin), 2000)],
            Enumerable.Repeat(ValueArray.Create(0), 2001));
        var algorithm = new ParticleSwarmOptimization
        {
            PersonalAttraction = 1,
            SocialAttraction = 1,
            VelocityUpdate = VelocityUpdate.Componentwise
        };

        var moved = Run(algorithm, ShiftedSphere, 1, start: start)[0].Population.Candidates.Skip(1).ToArray();

        moved.ShouldAllBe(position => position[0] >= 0 && position[0] < 2 && position[1] >= 0 && position[1] < 1
            && position[2] > -1 && position[2] <= 0);
        // Each variable has a random factor of its own.
        moved.Max(position => position[1] - (position[0] / 2)).ShouldBeGreaterThan(0.9);
    }

    [Fact]
    public void PersonalBest_IsTheBestPositionTheParticleVisited()
    {
        var states = Run(new ParticleSwarmOptimization { SwarmSize = 8 }, ShiftedSphere, 60);

        for (var particle = 0; particle < 8; particle++)
        {
            var best = states[0].Particles[particle].Current;
            foreach (var state in states)
            {
                var current = state.Particles[particle].Current;
                best = current.ObjectiveVector[0] < best.ObjectiveVector[0] ? current : best;
                state.PersonalBests.EvaluatedCandidates[particle].ShouldBe(best);
                state.Population.EvaluatedCandidates[particle].ShouldBe(current);
            }
        }
    }

    [Fact]
    public void AnUndefinedQuality_NeverReplacesADefinedPersonalBest()
    {
        var partlyUndefined = Problem(static x => x[0] < 0 ? double.NaN : x.Sum(static value => value * value), Box);

        var states = Run(new ParticleSwarmOptimization(), partlyUndefined, 200);

        states[0].Population.EvaluatedCandidates.ShouldContain(candidate => double.IsNaN(candidate.ObjectiveVector[0]));
        states[^1].PersonalBests.EvaluatedCandidates.ShouldAllBe(candidate => candidate.ObjectiveVector[0] < 1);
    }

    [Fact]
    public void Links_AreRenewedOnlyByARandomTopologyAndOnlyWithoutImprovement()
    {
        var renewals = 0;
        foreach (var (before, after) in Pairs(new RandomSwarmTopology()))
        {
            var improved = Best(after) < Best(before);
            (after.Informants == before.Informants).ShouldBe(improved);
            renewals += improved ? 0 : 1;
        }

        renewals.ShouldBeInRange(1, 98);
        Pairs(new RingSwarmTopology()).ShouldAllBe(pair => pair.Second.Informants == pair.First.Informants);

        static IEnumerable<(ParticleSwarmState First, ParticleSwarmState Second)> Pairs(SwarmTopology topology)
        {
            var states = Run(new ParticleSwarmOptimization { SwarmSize = 10, Topology = topology }, ShiftedSphere, 100);
            return states.Zip(states.Skip(1));
        }
    }

    [Fact]
    public void ATopologyFromOutside_ConnectsTheSwarm()
    {
        // Everyone listens to the first particle only.
        var star = new GivenTopology(static swarmSize => Enumerable.Repeat(ValueArray.Create(0), swarmSize).ToValueArray());

        var states = Run(new ParticleSwarmOptimization { SwarmSize = 5, Topology = star }, ShiftedSphere, 300);

        states.ShouldAllBe(state => state.Informants.Count == 5
            && state.Informants.All(informants => informants.Count == 1 && informants[0] == 0));
        Best(states[^1]).ShouldBeLessThan(1e-3);
    }

    // One list too few, and an index just past the last particle.
    [Theory]
    [InlineData(4, 0)]
    [InlineData(5, 5)]
    public void ATopologyFromOutside_WithInvalidLinks_IsNamedInTheError(int lists, int informant)
    {
        var topology = new GivenTopology(_ => Enumerable.Repeat(ValueArray.Create(informant), lists).ToValueArray());

        Should.Throw<InvalidOperationException>(
            () => Run(new ParticleSwarmOptimization { SwarmSize = 5, Topology = topology }, ShiftedSphere, 2))
            .Message.ShouldContain("Check the topology");
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void AnyState_ContinuesTheRunThatProducedIt(SwarmTopology topology, VelocityUpdate update, BoundHandling bounds)
    {
        // The swarm size of the state wins over the configured one.
        var algorithm = new ParticleSwarmOptimization
        {
            SwarmSize = 12,
            Topology = topology,
            VelocityUpdate = update,
            BoundHandling = bounds
        };
        var states = Run(algorithm, ShiftedSphere, 10);

        for (var saved = 0; saved < 9; saved++)
            Run(algorithm with { SwarmSize = 3 }, ShiftedSphere, 9 - saved, start: Copy(states[saved]), completedSteps: saved + 1)
                .ShouldBe(states.Skip(saved + 1));

        // Equal content without shared instances.
        static ParticleSwarmState Copy(ParticleSwarmState state)
        {
            var particles = state.Particles
                .Select(particle => new Particle(CopyOf(particle.Current), particle.Velocity, CopyOf(particle.PersonalBest)));
            return Swarm(particles, state.Informants);
        }

        static EvaluatedCandidate<RealVector> CopyOf(EvaluatedCandidate<RealVector> candidate)
        {
            return EvaluatedCandidate.From(
                new RealVector(candidate.Candidate.AsEnumerable()), new ObjectiveVector(candidate.ObjectiveVector.AsEnumerable()));
        }
    }

    public static TheoryData<string, ParticleSwarmState> InvalidStates
    {
        get
        {
            var at = At(ShiftedSphere, 1, 1, 1);
            var outside = At(ShiftedSphere, 1, 1, Math.BitIncrement(5.0));
            return new()
            {
                { "at least one particle", Swarm([], []) },
                { "2 particles and 1 lists", Swarm([new(at, Still, at), new(at, Still, at)], [[0]]) },
                { "only indices of particles", Swarm([new(at, Still, at)], [[1]]) },
                { "only indices of particles", Swarm([new(at, Still, at)], [[-1]]) },
                { "outside the search space", Swarm([new(outside, Still, at)], [[0]]) },
                { "outside the search space", Swarm([new(at, Still, outside)], [[0]]) },
                { "3 finite values", Swarm([new(at, new RealVector(0, 0), at)], [[0]]) },
                { "3 finite values", Swarm([new(at, new RealVector(0, 0, double.NaN), at)], [[0]]) }
            };
        }
    }

    [Theory]
    [MemberData(nameof(InvalidStates))]
    public void AStateThatDoesNotDescribeASwarm_IsRejected(string reason, ParticleSwarmState start)
    {
        Should.Throw<InvalidOperationException>(() => Run(new ParticleSwarmOptimization(), ShiftedSphere, 1, start: start))
            .Message.ShouldContain(reason);
    }

    [Fact]
    public void Reevaluation_RefreshesThePersonalBestsBeforeTheParticlesMove()
    {
        // The first particle remembers a bad position as the best possible one, so it does not listen to the second one until
        // that is corrected.
        var wrong = EvaluatedCandidate.From(new RealVector(-5, -5, -5), new ObjectiveVector(0.0));
        var good = At(ShiftedSphere, 1.7, 1.7, 1.7);
        var start = Swarm([new(wrong, Still, wrong), new(good, Still, good)], [[1], [0]]);
        var evaluations = new Counter();
        var algorithm = new ParticleSwarmOptimization { Topology = new GlobalSwarmTopology(), Reevaluation = Trigger.EveryNthIteration(2) };

        var run = algorithm.CreateRun(
            ShiftedSphere, RandomNumberGenerator.Create(1), [algorithm.Evaluator.Invocations.CountingCandidates(evaluations)],
            cancellationToken: TestContext.Current.CancellationToken);
        var states = run.Stream(start).AsEnumerable().Take(2).ToArray();

        states[0].Particles[1].PersonalBest.ShouldBe(good);
        states[0].Particles[0].PersonalBest.ShouldBe(wrong);
        states[0].Particles[0].Current.Candidate.ShouldBe(wrong.Candidate);
        states[1].Particles[0].Current.Candidate.ShouldNotBe(wrong.Candidate);
        states[1].Particles[0].PersonalBest.ObjectiveVector[0].ShouldBeGreaterThan(0);
        run.Result(evaluations).CurrentCount.ShouldBe(2 + 4);
    }

    // A limit of two evaluations refreshes the first two particles and leaves none for the moves.
    [Fact]
    public void Reevaluation_WithAUsedUpLimit_LeavesPersonalBestsTheirOldQuality()
    {
        var known = new[] { At(ShiftedSphere, 1, 1, 1), At(ShiftedSphere, 2, 2, 2), At(ShiftedSphere, 3, 3, 3) };
        var outdated = known.Select(static best => EvaluatedCandidate.From(best.Candidate, new ObjectiveVector(1000.0))).ToArray();
        var start = Swarm(outdated.Select(static best => new Particle(best, Still, best)), [[1], [2], [0]]);
        var algorithm = new ParticleSwarmOptimization
        {
            Evaluator = new ProblemEvaluator<RealVector>().LimitEvaluations(2, enforceLimitWithinBatch: true),
            Reevaluation = Trigger.EveryIteration()
        };

        var swarm = Run(algorithm, ShiftedSphere, 1, start: start)[0];

        swarm.PersonalBests.EvaluatedCandidates.ShouldBe([known[0], known[1], outdated[2]]);
    }

    // The objective gets worse by far in every iteration, so only a comparison with the refreshed bests finds improvements.
    [Fact]
    public void Links_AfterAReevaluation_AreRenewedByTheRefreshedBests()
    {
        var offset = 0.0;
        var problem = Problem(x => ShiftedSphere.Evaluate(x, RandomNumberGenerator.NoRandom)[0] + offset, Box);
        var algorithm = new ParticleSwarmOptimization { SwarmSize = 10, Reevaluation = Trigger.EveryIteration() };
        ParticleSwarmState? previous = null;
        var kept = 0;

        foreach (var state in algorithm
            .RunStreaming(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .AsEnumerable()
            .Take(60))
        {
            if (previous is not null)
            {
                var improved = Best(state) < previous.PersonalBests.Candidates
                    .Min(position => problem.Evaluate(position, RandomNumberGenerator.NoRandom)[0]);
                (state.Informants == previous.Informants).ShouldBe(improved);
                kept += improved ? 1 : 0;
            }

            previous = state;
            offset += 1000;
        }

        kept.ShouldBeInRange(1, 58);
    }

    // The squares of these distances overflow, and for the wider bounds so do the attractions.
    [Theory]
    [InlineData(1e200)]
    [InlineData(8e307)]
    public void Run_WithVeryWideBounds_StaysInsideThem(double limit)
    {
        var problem = Problem(x => x.Sum(value => Math.Abs((value / limit) - 0.3)), new(2, -limit, limit));

        foreach (var update in Enum.GetValues<VelocityUpdate>())
        {
            foreach (var bounds in Enum.GetValues<BoundHandling>())
            {
                var states = Run(new ParticleSwarmOptimization { VelocityUpdate = update, BoundHandling = bounds }, problem, 200);
                states.ShouldAllBe(state => state.Population.Candidates.All(problem.SearchSpace.Contains)
                    && state.Particles.All(particle => particle.Velocity.All(double.IsFinite)));
                Best(states[^1]).ShouldBeLessThan(1e-3);
            }
        }
    }

    [Fact]
    public void ASearchSpaceThatParticlesCannotMoveIn_IsReported()
    {
        Report(new(2, 0, double.PositiveInfinity)).ShouldContain("finite distance");
        Report(new(2, double.MinValue, double.MaxValue)).ShouldContain("finite distance");
        Report(new(0, 0, 1)).ShouldContain("at least one variable");

        static string Report(BoundedRealVectorSearchSpace searchSpace)
        {
            return Should.Throw<InvalidOperationException>(
                () => Run(new ParticleSwarmOptimization(), Problem(static _ => 0.0, searchSpace), 1)).Message;
        }
    }

    private static ParticleSwarmState Swarm(IEnumerable<Particle> particles, IEnumerable<ValueArray<int>> informants)
    {
        return new() { Particles = particles.ToValueArray(), Informants = informants.ToValueArray() };
    }

    private static EvaluatedCandidate<RealVector> At(
        FuncProblem<RealVector, BoundedRealVectorSearchSpace> problem, params double[] position)
    {
        var candidate = new RealVector(position.AsEnumerable());
        return EvaluatedCandidate.From(candidate, problem.Evaluate(candidate, RandomNumberGenerator.NoRandom));
    }

    private static FuncProblem<RealVector, BoundedRealVectorSearchSpace> Problem(
        Func<RealVector, double> function, BoundedRealVectorSearchSpace searchSpace)
    {
        return FuncProblem.Create(function, searchSpace, SingleObjective.Minimize);
    }

    private static double Best(ParticleSwarmState state) =>
        state.PersonalBests.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);

    private static ParticleSwarmState[] Run(
        ParticleSwarmOptimization algorithm, IProblem<RealVector, BoundedRealVectorSearchSpace> problem, int count,
        int seed = 1, ParticleSwarmState? start = null, int completedSteps = 0)
    {
        var random = new ContinuedRandom(RandomNumberGenerator.Create(seed), completedSteps);
        return algorithm.RunStreaming(problem, random, start, TestContext.Current.CancellationToken)
            .AsEnumerable()
            .Take(count)
            .ToArray();
    }

    private sealed record GivenTopology(Func<int, ValueArray<ValueArray<int>>> Links) : SwarmTopology
    {
        public override ValueArray<ValueArray<int>> Connect(int swarmSize, IRandomNumberGenerator random) => Links(swarmSize);
    }

    // Gives the steps of a continued run the streams they have in the uninterrupted run. Steps fork by their number.
    private sealed class ContinuedRandom(IRandomNumberGenerator random, int completedSteps) : IRandomNumberGenerator
    {
        public double NextDouble() => random.NextDouble();
        public ulong NextUInt64() => random.NextUInt64();
        public IRandomNumberGenerator Fork(ulong forkKey) => random.Fork(forkKey + (ulong)completedSteps);
    }
}
