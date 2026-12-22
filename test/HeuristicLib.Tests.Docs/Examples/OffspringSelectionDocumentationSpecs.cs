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
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Docs.Examples;

public sealed class OffspringSelectionDocumentationSpecs
{
    [Fact]
    public async Task OrdinarySetupAndProgress()
    {
#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region osga-ordinary
        var problem = new TravelingSalesmanProblem();
        var algorithm = OffspringSelectionGeneticAlgorithm.For(problem,
            populationSize: 30, maximumGenerations: 20,
            maximumSelectionPressure: 10, offspringBatchSize: 10);

        var attempts = algorithm.Iterations.Trace(observation => observation.State.AttemptedOffspring);
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [attempts]);
        var final = await run.CompleteAsync();
        var values = run.Result(attempts).Snapshot().Values;
        for (var generation = 1; generation < values.Length; generation++)
        {
            var pressure = values[generation] / (double)algorithm.PopulationSize;
            Console.WriteLine($"Generation {generation}: {values[generation]} attempts, pressure {pressure:F2}");
        }
        #endregion osga-ordinary
#pragma warning restore xUnit1051

        final.Population.EvaluatedCandidates.Count.ShouldBe(30);
        values.Length.ShouldBe(final.Generation + 1);
        values.Skip(1).ShouldBe([118L, 260L, 302L]);
        final.SelectionPressureLimitReached.ShouldBeTrue();
        FigureData.Write("offspring-selection", new JsonObject
        {
            ["size"] = algorithm.PopulationSize,
            ["limit"] = algorithm.MaximumSelectionPressure,
            ["attempts"] = FigureData.Numbers(values.Skip(1).Select(value => (double)value))
        });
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
