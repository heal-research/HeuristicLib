using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.ParticleSwarm;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.ParticleSwarm;

/// <summary>
/// A particle swarm moves its particles itself, so it has no variation operators to configure. Limits, targets, analyzers
/// and continued runs work as for every other algorithm.
/// </summary>
public class ParticleSwarmOptimizationSpecs
{
    private static readonly TestFunctionProblem Problem = new(new SphereFunction(dimension: 5));

    [Fact]
    public async Task AnEvaluationBudgetAndATarget_EndTheRun()
    {
        var algorithm = new ParticleSwarmOptimization { MaximumIterations = null };

        var limited = algorithm
            .TerminatedBy(new TargetTerminator<RealVector>(1e-6))
            .LimitedToCandidates(algorithm.Evaluator, 20_000);
        var quality = limited.Algorithm.Iterations.TracePopulationQuality();
        var run = limited.CreateRun(
            Problem, RandomNumberGenerator.Create(seed: 42), [quality], cancellationToken: TestContext.Current.CancellationToken);

        var state = await run.CompleteAsync();

        state.Population.EvaluatedCandidates.Min(position => position.ObjectiveVector[0]).ShouldBeLessThanOrEqualTo(1e-6);
        run.Result(quality).Snapshot()[^1].Value.Best[0].ShouldBeLessThanOrEqualTo(1e-6);
    }

    /// <summary>Particles leave good positions again, so the result of a run is the best position any of them remembers.</summary>
    [Fact]
    public async Task ThePersonalBests_HoldTheBestPositionOfTheRun()
    {
        var algorithm = new ParticleSwarmOptimization { SwarmSize = 10, MaximumIterations = 30 };
        var quality = algorithm.Iterations.TracePopulationQuality();
        var run = algorithm.CreateRun(
            Problem, RandomNumberGenerator.Create(seed: 1), [quality], cancellationToken: TestContext.Current.CancellationToken);

        var state = await run.CompleteAsync();

        state.PersonalBests.EvaluatedCandidates.Min(position => position.ObjectiveVector[0])
            .ShouldBe(run.Result(quality).Snapshot().Min(iteration => iteration.Value.Best[0]));
    }

    /// <summary>A topology is a configuration of its own, so a grid varies its settings like those of an operator.</summary>
    [Fact]
    public async Task AGrid_VariesTheTopologyAndItsSettings()
    {
        var algorithm = new ParticleSwarmOptimization { SwarmSize = 10, MaximumIterations = 5 };
        var topologies = algorithm.AsParameterGrid()
            .VaryBy(ParticleSwarmOptimization.TopologyParameter, [new GlobalSwarmTopology(), new RingSwarmTopology()]);
        var neighbors = (algorithm with { Topology = new RingSwarmTopology() }).AsParameterGrid()
            .VaryBy("Topology.NeighborsPerSide", [1, 2]);

        var results = await Experiment.Create([topologies, neighbors], repetitions: 1)
            .RunToCompletionAsync(Problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        results.Select(result => result.State.Informants[0].Count).ShouldBe([10, 3, 3, 5]);
    }

    /// <summary>The state holds velocities, personal bests and links, so a later run goes on from them.</summary>
    [Fact]
    public async Task ASavedState_ContinuesTheSearchInALaterRun()
    {
        var algorithm = new ParticleSwarmOptimization { SwarmSize = 20, MaximumIterations = 50 };

        var saved = await algorithm.RunToCompletionAsync(
            Problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);
        var continued = await algorithm.RunToCompletionAsync(
            Problem, RandomNumberGenerator.Create(seed: 2), saved, TestContext.Current.CancellationToken);

        continued.Particles.Count.ShouldBe(20);
        for (var i = 0; i < 20; i++)
            continued.Particles[i].PersonalBest.ObjectiveVector[0]
                .ShouldBeLessThanOrEqualTo(saved.Particles[i].PersonalBest.ObjectiveVector[0]);
        continued.PersonalBests.EvaluatedCandidates.Min(position => position.ObjectiveVector[0])
            .ShouldBeLessThan(saved.PersonalBests.EvaluatedCandidates.Min(position => position.ObjectiveVector[0]));
    }
}
