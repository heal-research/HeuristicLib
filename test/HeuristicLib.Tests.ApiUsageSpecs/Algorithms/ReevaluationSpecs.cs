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
    [Theory]
    [InlineData(false, false, 20)]
    [InlineData(false, true, 30)]
    [InlineData(true, false, 20)]
    [InlineData(true, true, 30)]
    public void SharingCarriesTheEpochReadingAcrossStagesAndTurns(bool cycle, bool share, long expectedEvaluations)
    {
        using var problem = new DynamicTestFunctionProblem(RandomNumberGenerator.Create(1),
            new TestFunctionProblem(new SphereFunction(dimension: 3)),
            new EvaluationCountSchedule(10), UpdatePolicy.AfterEachIteration)
        {
            DeviationSigma = new(0.1, 0, 0, 0)
        };
        var trigger = Trigger.OnChange(Clock.FromEpoch(problem));
        var ga = GeneticAlgorithm.For(problem, new UniformDistributedCreator(), new SinglePointCrossover(), new UniformMutator(),
            populationSize: 10, maximumGenerations: 1, reevaluation: trigger);
        IAlgorithm<RealVector, PopulationState<RealVector>> search = cycle
            ? CycleAlgorithm.Create(ga) with { MaximumCycles = 2 }
            : ga.Then(ga);
        if (share)
            search = search.Sharing(trigger);

        var evaluations = new Counter();
        var run = search.ApplyingIterationUpdates().CreateRun(problem, RandomNumberGenerator.Create(2),
            [ga.Evaluator.Invocations.CountingCandidates(evaluations)], cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        // Only a shared trigger remembers the epoch in which the first stage created the ten parents.
        run.Result(evaluations).CurrentCount.ShouldBe(expectedEvaluations);
    }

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
