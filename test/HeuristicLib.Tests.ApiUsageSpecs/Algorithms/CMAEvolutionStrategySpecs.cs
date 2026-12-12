using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Algorithms;

/// <summary>
/// CMA-ES owns its sampling and adaptation, so it has no variation operators to configure. Limits, targets, analyzers
/// and continued runs work as for every other algorithm.
/// </summary>
#pragma warning disable S101
public class CMAEvolutionStrategySpecs
#pragma warning restore S101
{
    [Fact]
    public async Task AnEvaluationBudgetAndATarget_EndTheRun()
    {
        var problem = new TestFunctionProblem(new RosenbrockFunction(dimension: 2));
        var algorithm = new CMAEvolutionStrategy { MaximumGenerations = null };

        var limited = algorithm
            .TerminatedBy(new TargetTerminator<RealVector>(1e-6))
            .LimitedToCandidates(algorithm.Evaluator, 10_000);
        var quality = limited.Algorithm.Iterations.TracePopulationCandidates();
        var run = limited.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [quality], cancellationToken: TestContext.Current.CancellationToken);

        var state = await run.CompleteAsync();

        state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]).ShouldBeLessThanOrEqualTo(1e-6);
        state.StopReason.ShouldBeNull();
        run.Result(quality).SampleCount.ShouldBe(state.Distribution.Generation);
    }

    /// <summary>The state holds the learned distribution, so a later run goes on from it instead of learning it again.</summary>
    [Fact]
    public async Task ASavedState_ContinuesTheSearchInALaterRun()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 5));
        var algorithm = new CMAEvolutionStrategy { MaximumGenerations = 50 };

        var saved = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);
        var continued = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 2), saved, TestContext.Current.CancellationToken);

        continued.Distribution.Generation.ShouldBe(100);
        continued.Distribution.StepSize.ShouldBeLessThan(saved.Distribution.StepSize);
    }
}
