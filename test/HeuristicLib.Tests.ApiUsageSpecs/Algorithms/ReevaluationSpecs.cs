using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Algorithms;

public sealed class ReevaluationSpecs
{
    [Fact]
    public void TheFirstGenerationAfterAnEpochChangeRefreshesThePopulation()
    {
        using var problem = new DynamicTestFunctionProblem(RandomNumberGenerator.Create(1),
            new TestFunctionProblem(new SphereFunction(dimension: 3)),
            new EvaluationCountSchedule(20), UpdatePolicy.AfterEachIteration)
        {
            DeviationSigma = new(0.1, 0, 0, 0)
        };
        var ga = GeneticAlgorithm.For(problem, new UniformDistributedCreator(), new SinglePointCrossover(), new UniformMutator(),
            populationSize: 10, maximumGenerations: 3,
            reevaluation: Trigger.OnChange(Clock.FromEpoch(problem)));
        var evaluations = new Counter();
        var run = ga.ApplyingIterationUpdates().CreateRun(problem, RandomNumberGenerator.Create(2),
            [ga.Evaluator.Invocations.CountingCandidates(evaluations)], cancellationToken: TestContext.Current.CancellationToken);

        // Initialization and generation one exhaust the first epoch. Generation two evaluates parents and offspring.
        var states = run.Stream();
        states.AsEnumerable().Select(_ => run.Result(evaluations).CurrentCount).ToArray().ShouldBe([10L, 20L, 40L]);
    }
}
