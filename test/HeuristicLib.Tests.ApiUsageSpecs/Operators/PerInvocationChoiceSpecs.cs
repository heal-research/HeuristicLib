using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Operators;

public sealed class PerInvocationChoiceSpecs
{
    [Fact]
    public void AWeightedChoiceMutatesEachOffspringBatchWithOneOfItsMutators()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 3));
        var fineTuning = new GaussianMutator(positions: 0.3, mutationStrength: 0.1);
        var exploring = new GaussianMutator(positions: 1.0, mutationStrength: 2.0);
        var mutator = ChoosePerInvocationOperator.Create([fineTuning, exploring], weights: [3.0, 1.0]);
        var algorithm = GeneticAlgorithm.For(problem,
            creator: new UniformDistributedCreator(problem.SearchSpace),
            crossover: new UniformArithmeticCrossover(),
            mutator: mutator,
            populationSize: 10,
            maximumGenerations: 5,
            mutationRate: 1.0);
        var fineTuningCalls = new Counter();
        var exploringCalls = new Counter();
        var choiceCalls = new Counter();

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(7), [fineTuning.Invocations.Counting(fineTuningCalls), exploring.Invocations.Counting(exploringCalls), mutator.Invocations.Counting(choiceCalls)], cancellationToken: TestContext.Current.CancellationToken);
        var states = run.Stream()
            .ToList();

        states.Count.ShouldBe(5);
        mutator.Weights.ShouldBe([3.0, 1.0]);
        run.Result(choiceCalls).CurrentCount.ShouldBePositive();
        (run.Result(fineTuningCalls).CurrentCount + run.Result(exploringCalls).CurrentCount).ShouldBe(run.Result(choiceCalls).CurrentCount);
    }
}
