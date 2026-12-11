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

namespace HEAL.HeuristicLib.Tests.Docs.Examples;

public sealed class OffspringSelectionDocumentationSpecs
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
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [pressure], cancellationToken: cancellationToken);
        var final = await run.CompleteAsync();
        #endregion osga-ordinary

        final.Population.EvaluatedCandidates.Count.ShouldBe(30);
        run.Result(pressure).SampleCount.ShouldBeGreaterThanOrEqualTo(2);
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
            [mutations, invocations.Counting(calls), invocations.Timing(duration)], cancellationToken: cancellationToken);
        var final = await run.CompleteAsync();
        var mutationCalls = run.Result(calls).CurrentCount;
        var mutationTime = run.Result(duration).CurrentDuration;
        Console.WriteLine($"Mutation: {mutationCalls} calls in {mutationTime.TotalMilliseconds:F2} ms");
        #endregion osga-external

        final.Population.EvaluatedCandidates.Count.ShouldBe(20);
        mutationCalls.ShouldBeGreaterThan(0);
        mutationCalls.ShouldBe(run.Result(mutations).SampleCount);
    }

    #region osga-swap
    public sealed record ExternalSwap : SingleCandidateMutator<Permutation>
    {
        public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random)
        {
            return parent.SwapRandomIndices(random);
        }
    }
    #endregion osga-swap

    [Fact]
    public void FactorConfiguration()
    {
        #region osga-factors
        var algorithm = OffspringSelectionGeneticAlgorithm.For(new TravelingSalesmanProblem());
        var fixedFactor = algorithm with { ComparisonFactor = 0.8, MaximumGenerations = null };
        var ramp = algorithm with { ComparisonFactor = new LinearComparisonFactor(0, 1) };
        var explicitRamp = algorithm with
        {
            ComparisonFactor = new LinearComparisonFactor(0, 1, Generations: 200),
            MaximumGenerations = null
        };
        #endregion osga-factors

        fixedFactor.ComparisonFactor.GetValue(0, null).ShouldBe(0.8);
        ramp.ComparisonFactor.GetValue(998, 999).ShouldBe(1);
        explicitRamp.ComparisonFactor.GetValue(199, null).ShouldBe(1);
    }
}
