#region osga-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;
#endregion osga-imports

namespace HEAL.HeuristicLib.Tests.Docs.Algorithms;

public class OffspringSelectionDocumentationSpecs
{
    [Fact]
    public async Task OrdinarySetupAndProgress()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        #region osga-ordinary
        var problem = new TravelingSalesmanProblem();
        var algorithm = OffspringSelectionGeneticAlgorithm.For(problem,
            populationSize: 30, maximumGenerations: 20,
            maximumSelectionPressure: 10, offspringBatchSize: 10);

        var pressure = algorithm.Iterations.Trace(observation => observation.State.SelectionPressure);
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [pressure]);
        var final = await run.CompleteAsync(cancellationToken: cancellationToken);
        #endregion osga-ordinary

        Assert.Equal(30, final.Population.EvaluatedCandidates.Count);
        Assert.True(run.Result(pressure).SampleCount >= 2);
    }

    [Fact]
    public async Task ExternalOperatorIsObservedCountedAndTimed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        #region osga-external
        var problem = new TravelingSalesmanProblem();
        IOperator<Mutation, Permutation> mutation = new ExternalSwap();
        var algorithm = OffspringSelectionGeneticAlgorithm.For(problem,
            mutator: mutation, mutationRate: 1,
            populationSize: 20, maximumGenerations: 5,
            maximumSelectionPressure: 4, offspringBatchSize: 5,
            comparisonFactor: 1);

        var calls = new Counter();
        var duration = new Duration();
        var invocations = mutation.Invocations;
        var mutations = invocations.Trace(observation => observation.Offspring.Count);
        var budgeted = algorithm.LimitedToCandidates(algorithm.Evaluator, 100);
        var run = budgeted.CreateRun(problem, RandomNumberGenerator.Create(seed: 42),
            [mutations, invocations.Counting(calls), invocations.Timing(duration)]);
        var final = await run.CompleteAsync(cancellationToken: cancellationToken);
        var mutationCalls = run.Result(calls).CurrentCount;
        var mutationTime = run.Result(duration).CurrentDuration;
        Console.WriteLine($"Mutation: {mutationCalls} calls in {mutationTime.TotalMilliseconds:F2} ms");
        #endregion osga-external

        Assert.Equal(20, final.Population.EvaluatedCandidates.Count);
        Assert.True(mutationCalls > 0);
        Assert.Equal(mutationCalls, run.Result(mutations).SampleCount);
    }

    #region osga-swap
    public sealed record ExternalSwap : SingleCandidateMutator<Permutation>
    {
        public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) =>
            parent.SwapRandomIndices(random);
    }
    #endregion osga-swap

    [Fact]
    public void FactorConfiguration()
    {
        #region osga-factors
        var algorithm = OffspringSelectionGeneticAlgorithm.For(new TravelingSalesmanProblem());
        var fixedFactor = algorithm with { ComparisonFactor = 0.8, MaximumGenerations = null };
        var ramp = algorithm with { ComparisonFactor = ComparisonFactor.Linear(0, 1) };
        var explicitRamp = algorithm with
        {
            ComparisonFactor = ComparisonFactor.Linear(0, 1, generations: 200),
            MaximumGenerations = null
        };
        #endregion osga-factors

        Assert.Equal(0.8, fixedFactor.ComparisonFactor.GetValue(0, null));
        Assert.Equal(1, ramp.ComparisonFactor.GetValue(998, 999));
        Assert.Equal(1, explicitRamp.ComparisonFactor.GetValue(199, null));
    }
}
