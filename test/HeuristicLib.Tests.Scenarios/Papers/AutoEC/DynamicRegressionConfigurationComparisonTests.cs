using System.Text.Json;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Problems.MachineLearning;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public sealed partial class DynamicRegressionDifficultyProbeTests
{
    private const int ComparisonEpochs = 6;
    private const int ComparisonEpochBudget = 480;
    private static readonly int[] ComparisonRunSeeds = [123, 124, 125];
    private static readonly string[] ComparisonBenchmarks =
        ["friedman-abrupt-control", "oscillatory-product-abrupt", "saturating-interaction-abrupt"];
    // First four cases isolate population size and mutation rate; the last two isolate the mutator at high rate.
    private static readonly FixedRegressionConfiguration[] ComparisonConfigurations =
    [
        new("small-low-mixed", 8, 0.01, "mixed"),
        new("small-high-mixed", 8, 0.2, "mixed"),
        new("large-low-mixed", 20, 0.01, "mixed"),
        new("large-high-mixed", 20, 0.2, "mixed"),
        new("small-high-node", 8, 0.2, "node"),
        new("small-high-subtree", 8, 0.2, "subtree")
    ];

    [Fact]
    public async Task FixedConfigurations_ExportPairedRegressionComparison()
    {
        var ct = TestContext.Current.CancellationToken;
        var directory = Path.Combine(FindRepositoryRoot(), "artifacts", "autoec-regression-comparisons",
            $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var results = new List<FixedRegressionRun>();
        foreach (var benchmark in ComparisonBenchmarks)
        {
            var instance = CreateInstance(benchmark);
            await File.WriteAllTextAsync(Path.Combine(directory, benchmark + ".instance.json"),
                DynamicRegressionInstanceJson.Serialize(instance), ct);
            foreach (var seed in ComparisonRunSeeds)
            {
                using var initializationProblem = CreateComparisonProblem(instance);
                var creator = ResolutionScope.Create().For<ExpressionTree, ExpressionTreeSearchSpace,
                    ConceptDriftSymbolicRegressionProblem>(initializationProblem).Resolve(new ProbabilisticTreeCreator());
                var initialPool = creator.Create(ComparisonConfigurations.Max(config => config.PopulationCount),
                    RandomNumberGenerator.Create(seed)).ToArray();
                await File.WriteAllTextAsync(Path.Combine(directory, $"{benchmark}_seed-{seed}.initial-pool.json"),
                    JsonSerializer.Serialize(initialPool.Select(tree => tree.ToInfixString()), JsonOptions), ct);
                foreach (var config in ComparisonConfigurations)
                    results.Add(await RunFixedConfiguration(instance, config, seed, initialPool));
            }
        }

        results.Count.ShouldBe(ComparisonBenchmarks.Length * ComparisonRunSeeds.Length * ComparisonConfigurations.Length);
        var summaries = results.Select(run =>
        {
            var baseline = results.Single(other => other.Benchmark == run.Benchmark && other.AlgorithmSeed == run.AlgorithmSeed &&
                other.Configuration.Id == ComparisonConfigurations[0].Id);
            var lateLoss = run.Epochs.TakeLast(2).Average(epoch => epoch.FinalRelativeExcessMse);
            var baselineLoss = baseline.Epochs.TakeLast(2).Average(epoch => epoch.FinalRelativeExcessMse);
            return new
            {
                run.Benchmark,
                RunSeed = run.AlgorithmSeed,
                Configuration = run.Configuration.Id,
                LateMeanRelativeExcessMse = lateLoss,
                PairedDifferenceFromBaseline = lateLoss - baselineLoss
            };
        }).ToArray();
        await File.WriteAllTextAsync(Path.Combine(directory, "comparison.json"), JsonSerializer.Serialize(new
        {
            SchemaVersion = "autoec-regression-fixed-comparison/v1",
            ProblemSeed,
            RunSeeds = ComparisonRunSeeds,
            SampleCount,
            Epochs = ComparisonEpochs,
            EvaluationsPerEpoch = ComparisonEpochBudget,
            Configurations = ComparisonConfigurations,
            Algorithm = "plain GA; fixed configuration; no racing",
            Crossover = nameof(SubtreeCrossover),
            MixedMutators = new[] { nameof(NodeReplacementMutator), nameof(LocalPerturbationMutator), nameof(ShrinkSubtreeMutator), nameof(SubtreeMutator) },
            EpochsPerConcept = 2,
            TournamentSize = 3,
            Elites = 1,
            MaximumLength = 63,
            MaximumDepth = 10,
            Operations = new[] { "+", "-", "*", "sin", "aq" },
            ConstantDistribution = "uniform[-5,5)",
            Refiner = nameof(NumericParameterFittingRefiner),
            FittingIterations = 5,
            Normalization = "(MSE-groundTruthMse)/abs(groundTruthMse)",
            Initialization = "same ordered raw candidate pool per benchmark/seed; smaller populations take its prefix; fresh run RNG with the paired seed",
            Budget = "exact completed-epoch problem evaluations, including initialization and survivor refresh; internal LM work excluded",
            FinalRefresh = "one extra population evaluation in the terminal epoch; exported but excluded from summaries",
            Interpretation = "three run seeds on one problem seed; exploratory sensitivity check, not a significance test or racing comparison",
            Summaries = summaries,
            Runs = results
        }, JsonOptions), ct);
        await File.WriteAllLinesAsync(Path.Combine(directory, "summary.csv"),
            new[] { "benchmark,runSeed,configuration,lateMeanRelativeExcessMse,pairedDifferenceFromBaseline" }
                .Concat(summaries.Select(row => string.Join(",", row.Benchmark, row.RunSeed, row.Configuration,
                    Number(row.LateMeanRelativeExcessMse), Number(row.PairedDifferenceFromBaseline)))), ct);
        await File.WriteAllLinesAsync(Path.Combine(directory, "trace.csv"),
            new[] { "benchmark,runSeed,configuration,epoch,targetIndex,evaluations,evaluationsInEpoch,phase,rawMse,groundTruthMse,relativeExcessMse,bestRelativeExcessMseInEpoch" }
                .Concat(results.SelectMany(run => run.Trace.Select(point => string.Join(",", run.Benchmark, run.AlgorithmSeed,
                    run.Configuration.Id, point.Epoch, point.TargetIndex, point.Evaluations,
                    point.Evaluations - ((long)point.Epoch * ComparisonEpochBudget), point.Phase,
                    Number(point.RawMse), Number(point.GroundTruthMse), Number(point.RelativeExcessMse),
                    Number(point.BestRelativeExcessMseInEpoch))))), ct);
        output.WriteLine($"Fixed-configuration comparison: {directory}");
        foreach (var group in summaries.GroupBy(row => row.Benchmark))
            foreach (var configuration in group.GroupBy(row => row.Configuration))
                output.WriteLine($"{group.Key}, {configuration.Key}: mean paired difference = {Number(configuration.Average(row => row.PairedDifferenceFromBaseline))}");
    }

    private static async Task<FixedRegressionRun> RunFixedConfiguration(DynamicRegressionInstance instance,
        FixedRegressionConfiguration config, int seed, ExpressionTree[] initialPool)
    {
        using var problem = CreateComparisonProblem(instance);
        var rawEvaluator = new ProblemEvaluator<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>();
        var evaluator = rawEvaluator.WithDynamicRelativeRegressionQuality(problem, new CurrentTargetProvider());
        var refiner = new NumericParameterFittingRefiner { MaximumIterations = 5 };
        var refresh = new ReevaluationInterceptor<ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>(evaluator)
        { Refiner = refiner };
        IOperator<Mutation, ExpressionTree> mutator = config.Mutator switch
        {
            "node" => new NodeReplacementMutator(),
            "subtree" => new SubtreeMutator(),
            "mixed" => new ChoosePerItem<Mutation, ExpressionTree>([
                new NodeReplacementMutator(), new LocalPerturbationMutator(), new ShrinkSubtreeMutator(), new SubtreeMutator()]),
            _ => throw new ArgumentOutOfRangeException(nameof(config))
        };
        (ComparisonEpochBudget % config.PopulationCount).ShouldBe(0);
        var maximumGenerations = (ComparisonEpochs * ComparisonEpochBudget / config.PopulationCount) + 1;
        var algorithm = GeneticAlgorithm.Create(
            new PredefinedCandidatesCreator<ExpressionTree>(initialPool, new ProbabilisticTreeCreator()),
            new SubtreeCrossover(), mutator, TournamentSelector.For(problem, tournamentSize: 3), evaluator,
            populationSize: config.PopulationCount, mutationRate: config.MutationRate, elites: 1,
            maximumGenerations: maximumGenerations, refiner: refiner,
            interceptor: new PipelineInterceptor<ExpressionTree, PopulationState<ExpressionTree>>([new CompleteEpochInterceptor(), refresh]));
        var epoch = Clock.FromEpoch(problem);
        var evaluations = new ProblemEvaluationClock(problem);
        var rawTrace = rawEvaluator.Invocations.Trace(observation => observation.Candidates.ToEvaluated(observation.ObjectiveVectors)
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!, [epoch, evaluations]);
        var normalizedTrace = evaluator.Invocations.Trace(observation => observation.Candidates.ToEvaluated(observation.ObjectiveVectors)
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!, [epoch, evaluations]);
        var run = algorithm.Substitute(rawTrace, normalizedTrace).CreateRun(problem, RandomNumberGenerator.Create(seed), cancellationToken: TestContext.Current.CancellationToken);
        await foreach (var state in run.Stream())
        {
            // Check freshness before the next generation can select these survivors as parents.
            var reference = ReferenceLoss(problem);
            reference.ShouldBeGreaterThan(1e-12);
            foreach (var candidate in state.Population.EvaluatedCandidates)
            {
                var loss = Metrics.MSE.Evaluate(candidate.Candidate.Evaluate(problem.CurrentData.Inputs), problem.CurrentData.Target.Values.Span);
                candidate.ObjectiveVector[0].ShouldBe((loss - reference) / reference,
                    1e-8 * Math.Max(1, Math.Abs(candidate.ObjectiveVector[0])));
            }
            if (problem.CurrentEpoch >= ComparisonEpochs)
                break;
        }
        problem.CurrentEpoch.ShouldBe(ComparisonEpochs);
        problem.TotalEvaluations.ShouldBe(((long)ComparisonEpochs * ComparisonEpochBudget) + config.PopulationCount);
        var raw = run.Result(rawTrace).Snapshot();
        var normalized = run.Result(normalizedTrace).Snapshot();
        raw.Count.ShouldBe(normalized.Count);
        var rows = new List<ProbePoint>();
        var bestByEpoch = new Dictionary<int, double>();
        for (var index = 0; index < raw.Count; index++)
        {
            var currentEpoch = raw[index].At(epoch);
            normalized[index].At(epoch).ShouldBe(currentEpoch);
            normalized[index].At(evaluations).ShouldBe(raw[index].At(evaluations));
            var relative = normalized[index].Value.ObjectiveVector[0];
            double.IsFinite(relative).ShouldBeTrue();
            var first = !bestByEpoch.TryGetValue(currentEpoch, out var best);
            bestByEpoch[currentEpoch] = best = first ? relative : Math.Min(best, relative);
            var targetIndex = instance.ConceptSequence[currentEpoch % instance.ConceptSequence.Count];
            var reference = instance.Noise.Select(value => value * value).Average();
            relative.ShouldBe((raw[index].Value.ObjectiveVector[0] - reference) / reference, 1e-8 * Math.Max(1, Math.Abs(relative)));
            var phase = currentEpoch == 0 ? "initialization" : "epoch-reevaluation";
            if (!first)
                phase = "offspring";
            rows.Add(new ProbePoint(currentEpoch, targetIndex, raw[index].At(evaluations), phase,
                raw[index].Value.ObjectiveVector[0], reference, relative, best,
                raw[index].Value.Candidate.ToInfixString(), raw[index].Value.Candidate.Length));
        }
        var epochs = rows.Where(row => row.Epoch < ComparisonEpochs).GroupBy(row => row.Epoch).Select(group =>
        {
            group.Last().Evaluations.ShouldBe((long)(group.Key + 1) * ComparisonEpochBudget);
            return new FixedRegressionEpoch(group.Key, group.First().TargetIndex,
                group.Key > 0 && group.First().TargetIndex != instance.ConceptSequence[(group.Key - 1) % instance.ConceptSequence.Count],
                group.First().RelativeExcessMse, group.Last().BestRelativeExcessMseInEpoch);
        }).ToArray();
        epochs.Select(item => item.Epoch).ShouldBe(Enumerable.Range(0, ComparisonEpochs));
        return new FixedRegressionRun(instance.Id, seed, config, problem.TotalEvaluations, epochs, rows);
    }

    private static ConceptDriftSymbolicRegressionProblem CreateComparisonProblem(DynamicRegressionInstance instance) =>
        new(instance, Metrics.MSE, new ExpressionTreeSearchSpace(63, 10,
                [Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication, Symbols.Sine, Symbols.AnalyticQuotient],
                instance.Inputs.Columns.Select(column => column.Name).ToArray(),
                [new EvolvableConstantSymbol(new UniformDoubleDistribution(-5, 5), NumericPerturbation.Default)]),
            new EvaluationCountSchedule(ComparisonEpochBudget), UpdatePolicy.AfterEachIteration);

    private sealed record FixedRegressionConfiguration(string Id, int PopulationCount, double MutationRate, string Mutator);
    private sealed record FixedRegressionEpoch(int Epoch, int TargetIndex, bool TargetChanged,
        double FirstRelativeExcessMse, double FinalRelativeExcessMse);
    private sealed record FixedRegressionRun(string Benchmark, int AlgorithmSeed, FixedRegressionConfiguration Configuration,
        long Evaluations, IReadOnlyList<FixedRegressionEpoch> Epochs, IReadOnlyList<ProbePoint> Trace);
}
