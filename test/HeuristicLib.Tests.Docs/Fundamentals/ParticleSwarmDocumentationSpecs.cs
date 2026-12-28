#region particle-swarm-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.ParticleSwarm;
using HEAL.HeuristicLib.TestFunctions;
#endregion particle-swarm-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public class ParticleSwarmDocumentationSpecs
{
    [Fact]
    public async Task TheBestPositionIsReadFromThePersonalBests()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region particle-swarm-run
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 5));
        var algorithm = new ParticleSwarmOptimization { SwarmSize = 40, MaximumIterations = 500 };

        var state = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);

        var best = state.PersonalBests.EvaluatedCandidates.MinBy(position => position.ObjectiveVector[0])!;
        Console.WriteLine($"{best.ObjectiveVector[0]:F4} at {best.Candidate}");
        #endregion particle-swarm-run

        best.ObjectiveVector[0]
            .ShouldBeLessThanOrEqualTo(state.Population.EvaluatedCandidates.Min(position => position.ObjectiveVector[0]));
        best.ObjectiveVector[0].ShouldBeLessThan(2.0);

        #region particle-swarm-ring
        var ring = algorithm with
        {
            Topology = new RingSwarmTopology { NeighborsPerSide = 1 },
            VelocityUpdate = VelocityUpdate.Componentwise
        };
        #endregion particle-swarm-ring

        var ringState = await ring.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        ringState.Informants[0].Order().ShouldBe([0, 1, 39]);
        ringState.PersonalBests.EvaluatedCandidates.Min(position => position.ObjectiveVector[0]).ShouldBeLessThan(2.0);
    }
}
