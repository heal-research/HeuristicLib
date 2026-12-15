using System.Globalization;
using System.Text.Json;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Problems.MachineLearning;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public sealed partial class DynamicRegressionDifficultyProbeTests(ITestOutputHelper output)
{
    private const int ProblemSeed = 321;
    private const int RunSeed = 123;
    private const int SampleCount = 128;
    private const int PopulationSize = 64;
    private const int EvaluationsPerEpoch = 1024;
    private const int EpochChanges = 30;
    private const int MaximumGenerations = 128;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    [Theory]
    [InlineData("friedman-stationary")]
    [InlineData("friedman-variable-drift")]
    [InlineData("polynomial-structural-drift")]
    public Task PlainGa_ExportsBoundedDifficultyTraces(string benchmark) => RunProbe(benchmark, EpochChanges);

    [Theory]
    [InlineData("oscillatory-product-abrupt")]
    [InlineData("saturating-interaction-abrupt")]
    [InlineData("friedman-abrupt-control")]
    [InlineData("friedman-incremental")]
    [InlineData("friedman-distractors")]
    public Task AdditionalTargets_ExportBoundedDifficultyTraces(string benchmark) => RunProbe(benchmark, epochChanges: 6);

    private async Task RunProbe(string benchmark, int epochChanges)
    {
        var instance = CreateInstance(benchmark);
        var maximumGenerations = Math.Max(MaximumGenerations,
            (epochChanges * ((EvaluationsPerEpoch + PopulationSize - 1) / PopulationSize)) + 1);
        OperationSymbol[] operations = [Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication, Symbols.Sine, Symbols.AnalyticQuotient];
        var variables = instance.Inputs.Columns.Select(column => column.Name).ToArray();
        var searchSpace = new ExpressionTreeSearchSpace(63, 10, operations, variables,
            [new EvolvableConstantSymbol(new UniformDoubleDistribution(-5, 5), NumericPerturbation.Default)]);
        using var problem = new ConceptDriftSymbolicRegressionProblem(instance, Metrics.MSE, searchSpace,
            new EvaluationCountSchedule(EvaluationsPerEpoch), UpdatePolicy.AfterEachIteration);
        var rawEvaluator =
            new ProblemEvaluator<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>();
        var evaluator = rawEvaluator.WithDynamicRelativeRegressionQuality(problem, new CurrentTargetProvider());
        var refiner = new NumericParameterFittingRefiner { MaximumIterations = 5 };
        var reevaluation = new ReevaluationInterceptor<ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>(evaluator)
        {
            Refiner = refiner
        };
        var algorithm = GeneticAlgorithm.Create(
            new ProbabilisticTreeCreator(), new SubtreeCrossover(),
            new ChoosePerItem<Mutation, ExpressionTree>([
                new NodeReplacementMutator(), new LocalPerturbationMutator(), new SubtreeMutator()
            ]),
            TournamentSelector.For(problem, tournamentSize: 3), evaluator,
            populationSize: PopulationSize, maximumGenerations: maximumGenerations, elites: 1, mutationRate: 0.2,
            interceptor: new PipelineInterceptor<ExpressionTree, PopulationState<ExpressionTree>>([new CompleteEpochInterceptor(), reevaluation]),
            refiner: refiner);

        var epoch = Clock.FromEpoch(problem);
        var evaluations = new ProblemEvaluationClock(problem);
        var rawTrace = rawEvaluator.Invocations.Trace(observation => observation.Candidates.ToEvaluated(observation.ObjectiveVectors)
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!, [epoch, evaluations]);
        var normalizedTrace = evaluator.Invocations.Trace(observation => observation.Candidates.ToEvaluated(observation.ObjectiveVectors)
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!, [epoch, evaluations]);
        var run = algorithm.Substitute(rawTrace, normalizedTrace).CreateRun(problem, RandomNumberGenerator.Create(RunSeed), cancellationToken: TestContext.Current.CancellationToken);
        var yieldedGenerations = 0;
        await foreach (var state in run.Stream())
        {
            yieldedGenerations++;
            var reference = ReferenceLoss(problem);
            reference.ShouldBeGreaterThan(1e-12);
            // A boundary refresh must happen before these survivors become parents of the next generation.
            foreach (var candidate in state.Population.EvaluatedCandidates)
            {
                var raw = Metrics.MSE.Evaluate(candidate.Candidate.Evaluate(problem.CurrentData.Inputs),
                    problem.CurrentData.Target.Values.Span);
                candidate.ObjectiveVector[0].ShouldBe((raw - reference) / reference,
                    1e-8 * Math.Max(1, Math.Abs(candidate.ObjectiveVector[0])));
            }

            if (problem.CurrentEpoch >= epochChanges)
                break;
        }

        problem.CurrentEpoch.ShouldBe(epochChanges);
        yieldedGenerations.ShouldBeLessThanOrEqualTo(maximumGenerations);
        problem.TotalEvaluations.ShouldBeLessThanOrEqualTo((epochChanges * EvaluationsPerEpoch) + PopulationSize);
        var rawPoints = run.Result(rawTrace).Snapshot();
        var normalizedPoints = run.Result(normalizedTrace).Snapshot();
        rawPoints.Count.ShouldBe(normalizedPoints.Count);
        var rows = new List<ProbePoint>();
        var referenceLosses = instance.Targets.Select(target =>
        {
            var predictions = target.Evaluate(instance.Inputs);
            var labels = predictions.Select((value, index) => value + instance.Noise[index]).ToArray();
            return Metrics.MSE.Evaluate(predictions, labels);
        }).ToArray();
        var bestByEpoch = new Dictionary<int, double>();
        for (var i = 0; i < rawPoints.Count; i++)
        {
            var currentEpoch = rawPoints[i].At(epoch);
            normalizedPoints[i].At(epoch).ShouldBe(currentEpoch);
            normalizedPoints[i].At(evaluations).ShouldBe(rawPoints[i].At(evaluations));
            var raw = rawPoints[i].Value;
            var relative = normalizedPoints[i].Value.ObjectiveVector[0];
            double.IsFinite(relative).ShouldBeTrue();
            var firstInEpoch = !bestByEpoch.TryGetValue(currentEpoch, out var best);
            best = firstInEpoch ? relative : Math.Min(best, relative);
            bestByEpoch[currentEpoch] = best;
            var targetIndex = instance.ConceptSequence[currentEpoch % instance.ConceptSequence.Count];
            relative.ShouldBe((raw.ObjectiveVector[0] - referenceLosses[targetIndex]) / referenceLosses[targetIndex],
                1e-8 * Math.Max(1, Math.Abs(relative)));
            var phase = currentEpoch == 0 ? "initialization" : "epoch-reevaluation";
            if (!firstInEpoch)
                phase = "offspring";
            rows.Add(new ProbePoint(currentEpoch, targetIndex, rawPoints[i].At(evaluations),
                phase,
                raw.ObjectiveVector[0], referenceLosses[targetIndex], relative, best,
                raw.Candidate.ToInfixString(), raw.Candidate.Length));
        }

        rows.Select(row => row.Epoch).Distinct().ShouldBe(Enumerable.Range(0, epochChanges + 1));
        rows.Count(row => row.Phase == "epoch-reevaluation").ShouldBe(epochChanges);

        var directory = Path.Combine(FindRepositoryRoot(), "artifacts", "autoec-regression-probes",
            $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{benchmark}");
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "instance.json"),
            DynamicRegressionInstanceJson.Serialize(instance), TestContext.Current.CancellationToken);
        var settings = new
        {
            SchemaVersion = "autoec-regression-probe/v1",
            ProblemSeed,
            RunSeed,
            SampleCount,
            PopulationSize,
            EvaluationsPerEpoch,
            EpochChanges = epochChanges,
            MaximumGenerations = maximumGenerations,
            YieldedGenerations = yieldedGenerations,
            Evaluations = problem.TotalEvaluations,
            Metric = "MSE",
            Normalization = "(loss-reference)/abs(reference)",
            Reference = "current ground-truth formula on current noisy data",
            ZeroReferencePolicy = "SignedInfinity",
            MaximumLength = 63,
            MaximumDepth = 10,
            Operations = operations.Select(operation => operation.Name).ToArray(),
            Variables = variables,
            ConstantDistribution = "uniform[-5,5)",
            ConstantPerturbation = "0.8 multiplicative uniform[-0.1,0.1); 0.2 resample initial distribution",
            Creator = nameof(ProbabilisticTreeCreator),
            Crossover = nameof(SubtreeCrossover),
            Mutators = new[]
                {
                    nameof(NodeReplacementMutator), nameof(LocalPerturbationMutator), nameof(SubtreeMutator)
                },
            MutationRate = 0.2,
            TournamentSize = 3,
            Elites = 1,
            LinearScaling = false,
            Refiner = nameof(NumericParameterFittingRefiner),
            FittingIterations = refiner.MaximumIterations,
            RefinementSemantics = "persistent; initial candidates, offspring and epoch survivors",
            FittingData = "active epoch training data",
            BudgetScope = "problem evaluations; internal LM model/Jacobian evaluations are not counted",
            BoundaryPolicy = "complete generation, apply epoch update, reevaluate survivors before next selection",
            Trace =
                "best evaluated candidate per batch; epoch best resets at changes; final epoch contains refresh only"
        };
        await File.WriteAllTextAsync(Path.Combine(directory, "settings.json"),
            JsonSerializer.Serialize(settings, JsonOptions), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory, "trace.json"), JsonSerializer.Serialize(rows, JsonOptions),
            TestContext.Current.CancellationToken);
        var csv = new List<string>
        {
            "epoch,targetIndex,evaluations,phase,rawMse,groundTruthMse,relativeExcessMse,bestRelativeExcessMseInEpoch"
        };
        csv.AddRange(rows.Select(row => string.Join(",", row.Epoch, row.TargetIndex, row.Evaluations, row.Phase,
            Number(row.RawMse), Number(row.GroundTruthMse), Number(row.RelativeExcessMse),
            Number(row.BestRelativeExcessMseInEpoch))));
        await File.WriteAllLinesAsync(Path.Combine(directory, "trace.csv"), csv, TestContext.Current.CancellationToken);
        output.WriteLine($"Probe artifacts: {directory}");
        foreach (var group in rows.Where(row => row.Epoch < epochChanges).GroupBy(row => row.Epoch))
            output.WriteLine(
                $"Epoch {group.Key}: best relative excess MSE = {Number(group.Last().BestRelativeExcessMseInEpoch)}");
    }

    private static DynamicRegressionInstance CreateInstance(string benchmark) => benchmark switch
    {
        "friedman-stationary" => DynamicRegressionBenchmarks.CreateFriedmanStationary(benchmark, ProblemSeed,
            SampleCount),
        "friedman-variable-drift" => DynamicRegressionBenchmarks.CreateFriedmanVariableDrift(benchmark, ProblemSeed,
            SampleCount, epochsPerConcept: 2),
        "polynomial-structural-drift" => DynamicRegressionBenchmarks.CreatePolynomialStructuralDrift(benchmark,
            ProblemSeed, SampleCount, epochsPerConcept: 2),
        "oscillatory-product-abrupt" => DynamicRegressionBenchmarks.CreateOscillatoryProductDrift(benchmark,
            ProblemSeed, SampleCount, epochsPerConcept: 2),
        "saturating-interaction-abrupt" => DynamicRegressionBenchmarks.CreateSaturatingInteractionDrift(benchmark,
            ProblemSeed, SampleCount, epochsPerConcept: 2),
        "friedman-incremental" => DynamicRegressionBenchmarks.CreateFriedmanVariableDrift(benchmark,
            ProblemSeed, SampleCount, epochsPerConcept: 1, transitionEpochs: 1),
        "friedman-abrupt-control" => DynamicRegressionBenchmarks.CreateFriedmanVariableDrift(benchmark,
            ProblemSeed, SampleCount, epochsPerConcept: 2),
        "friedman-distractors" => DynamicRegressionBenchmarks.CreateFriedmanVariableDrift(benchmark,
            ProblemSeed, SampleCount, epochsPerConcept: 2, irrelevantFeatureCount: 20),
        _ => throw new ArgumentOutOfRangeException(nameof(benchmark))
    };

    private static double ReferenceLoss(ConceptDriftSymbolicRegressionProblem problem) =>
        Metrics.MSE.Evaluate(problem.CurrentTarget.Evaluate(problem.CurrentData.Inputs),
            problem.CurrentData.Target.Values.Span);

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HEAL.HeuristicLib.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not find the repository root.");
    }

    private sealed record ProbePoint(
        int Epoch,
        int TargetIndex,
        long Evaluations,
        string Phase,
        double RawMse,
        double GroundTruthMse,
        double RelativeExcessMse,
        double BestRelativeExcessMseInEpoch,
        string Expression,
        int Length);

    private sealed class ProblemEvaluationClock(ConceptDriftSymbolicRegressionProblem problem) : IClock<long>
    {
        public IClockReading<long> CreateExecutionNode(ResolutionScope scope) => new Reading(problem);
        private sealed class Reading(ConceptDriftSymbolicRegressionProblem source) : IClockReading<long>
        {
            public long Read() => source.TotalEvaluations;
        }
    }

    private sealed class CurrentTargetProvider : IGroundTruthRegressorProvider<ConceptDriftSymbolicRegressionProblem>
    {
        public IRegressor GetGroundTruth(ConceptDriftSymbolicRegressionProblem problem) =>
            problem.CurrentTarget.ToRegressor();
    }

    // The standard reevaluation interceptor runs after a GA step. Apply changes before it so the returned population
    // is already fresh when the next step selects parents. Do not also install the later iteration-update aspect.
    private sealed record CompleteEpochInterceptor
        : StatelessInterceptor<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem,
            PopulationState<ExpressionTree>>
    {
        public override PopulationState<ExpressionTree> Transform(PopulationState<ExpressionTree> currentState,
                                                                  PopulationState<ExpressionTree>? previousState,
                                                                  IRandomNumberGenerator random,
                                                                  ExpressionTreeSearchSpace searchSpace,
                                                                  ConceptDriftSymbolicRegressionProblem problem)
        {
            ((IIterationUpdatable)problem).CompleteIteration();
            return currentState;
        }
    }
}
