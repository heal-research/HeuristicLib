using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Problems.MachineLearning;
using MetaOptimizationGenotype = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector>;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    private enum RegressionTargetStructure { Friedman, OscillatoryProduct, SaturatingInteraction }

    private sealed record RegressionScaffoldConfig(
        string Key, RegressionTargetStructure Structure, int IrrelevantFeatureCount = 5,
        int TransitionEpochs = 0, int EpochsPerConcept = 2)
    {
        public DynamicRegressionInstance CreateInstance(int seed) => Structure switch
        {
            RegressionTargetStructure.Friedman => DynamicRegressionBenchmarks.CreateFriedmanVariableDrift(
                Key, seed, MatrixRegressionSampleCount, MatrixRegressionNoiseStandardDeviation,
                epochsPerConcept: EpochsPerConcept, irrelevantFeatureCount: IrrelevantFeatureCount, transitionEpochs: TransitionEpochs),
            RegressionTargetStructure.OscillatoryProduct => DynamicRegressionBenchmarks.CreateOscillatoryProductDrift(
                Key, seed, MatrixRegressionSampleCount, MatrixRegressionNoiseStandardDeviation,
                epochsPerConcept: EpochsPerConcept, irrelevantFeatureCount: IrrelevantFeatureCount, transitionEpochs: TransitionEpochs),
            RegressionTargetStructure.SaturatingInteraction => DynamicRegressionBenchmarks.CreateSaturatingInteractionDrift(
                Key, seed, MatrixRegressionSampleCount, MatrixRegressionNoiseStandardDeviation,
                epochsPerConcept: EpochsPerConcept, irrelevantFeatureCount: IrrelevantFeatureCount, transitionEpochs: TransitionEpochs),
            _ => throw new InvalidOperationException($"Unknown regression target structure '{Structure}'.")
        };
    }

    private sealed class ConceptDriftSymRegAutoEcScenario(
        DynamicRegressionInstance instance,
        AutoEcChildAlgorithmKind childAlgorithmKind = AutoEcChildAlgorithmKind.GeneticAlgorithm,
        int runSeed = MatrixRunSeedRoot, int targetEpochChanges = MatrixScaffoldTargetEpochChanges, int noRacers = 2,
        int epochLength = MatrixScaffoldEpochLength, string? instanceFile = null)
        : AutoEcPaperScenario<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(childAlgorithmKind)
    {
        public override string ScenarioName => $"concept-drift-symreg-{FormatAlgorithmKind(ChildAlgorithmKind)}-auto-ec";
        public override int ProblemSeed => instance.Provenance.Seed ?? throw new InvalidOperationException("A paper instance must record its seed.");
        public override int RunSeed => runSeed;
        public override int TargetEpochChanges => targetEpochChanges;
        public override int NoRacers => noRacers;
        protected override int EpochLength => epochLength;
        protected override AutoEcParameterRange MutationRateRange => new("mutationRate", "real", 0.01, 0.2);
        protected override AutoEcParameterRange PopulationSizeRange => new("populationSize", "integer", 8, 20);
        protected override IReadOnlyList<AutoEcOperatorChoice<IOperator<Crossover, ExpressionTree>>> CrossoverChoices { get; } =
            CreateCrossoverChoices<ExpressionTree>([new(nameof(SubtreeCrossover), new SubtreeCrossover())]);
        protected override IReadOnlyList<AutoEcOperatorChoice<IOperator<Mutation, ExpressionTree>>> MutatorChoices { get; } =
            CreateMutatorChoices<ExpressionTree>([
                new(nameof(NodeReplacementMutator), new NodeReplacementMutator()),
                new(nameof(LocalPerturbationMutator), new LocalPerturbationMutator()),
                new(nameof(ShrinkSubtreeMutator), new ShrinkSubtreeMutator()),
                new(nameof(SubtreeMutator), new SubtreeMutator())]);

        public override ConceptDriftSymbolicRegressionProblem CreateProblem() => new(instance, Metrics.MSE,
            new ExpressionTreeSearchSpace(63, 10,
                [Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication, Symbols.Sine, Symbols.AnalyticQuotient],
                instance.Inputs.Columns.Select(column => column.Name).ToArray(),
                [new EvolvableConstantSymbol(new UniformDoubleDistribution(-5, 5), NumericPerturbation.Default)]),
            new EvaluationCountSchedule(EpochLength), UpdatePolicy.AfterEachIteration);

        public override IOperator<Evaluation, ExpressionTree> CreateEvaluator(ConceptDriftSymbolicRegressionProblem problem) =>
            ProblemEvaluator.For(problem).WithDynamicRelativeRegressionQuality(problem, new CurrentConceptTargetProvider());

        public override AutoEcProblemDescription CreateProblemDescription()
        {
            var parameters = instance.Provenance.Parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value);
            parameters["Rows"] = instance.Inputs.RowCount.ToString();
            parameters["Generator"] = instance.Provenance.Generator;
            parameters["GeneratorVersion"] = instance.Provenance.Version;
            parameters["QualityScale"] = "RelativeExcessMSE";
            parameters["Metric"] = "MSE";
            parameters["Normalization"] = "(MSE-groundTruthMse)/abs(groundTruthMse)";
            parameters["GroundTruth"] = "CurrentTarget on current noisy data";
            parameters["ZeroGroundTruthLossPolicy"] = nameof(RelativeQualityZeroBestKnownPolicy.SignedInfinity);
            parameters["UpdatePolicy"] = nameof(UpdatePolicy.AfterEachIteration);
            parameters["EpochLength"] = EpochLength.ToString();
            if (instanceFile is not null)
                parameters["InstanceFile"] = instanceFile;
            return new AutoEcProblemDescription("ConceptDriftSymbolicRegression", instance.Id, parameters);
        }

        public override AutoEcBaseAlgorithmDescription CreateBaseAlgorithmDescription() => new(FormatAlgorithmKind(ChildAlgorithmKind),
            new Dictionary<string, string>
            {
                ["Encoding"] = "SymbolicExpressionTree",
                ["Creator"] = nameof(ProbabilisticTreeCreator),
                ["Crossover"] = "Raced",
                ["Mutator"] = "Raced",
                ["Selector"] = "TournamentSelector",
                ["TournamentSize"] = "3",
                ["Elites"] = "1",
                ["MaximumLength"] = "63",
                ["MaximumDepth"] = "10",
                ["Operations"] = "+,-,*,sin,aq",
                ["ConstantDistribution"] = "uniform[-5,5)",
                ["Refiner"] = nameof(NumericParameterFittingRefiner),
                ["FittingIterations"] = "5",
                ["RefinementSemantics"] = "Persistent; refresh transferred population before parent selection",
                ["BudgetScope"] = "Problem evaluations; internal LM model/Jacobian work is not counted",
                ["HypermutationRate"] = HypermutationRate.ToString("R"),
                ["HypermutationDuration"] = HypermutationDuration.ToString(),
                ["ChangeTriggeredImmigrantRate"] = ChangeTriggeredImmigrantRate.ToString("R")
            });

        protected override IAlgorithm<ExpressionTree, PopulationState<ExpressionTree>> CreateAlgorithm(
            ConceptDriftSymbolicRegressionProblem problem, IOperator<Evaluation, ExpressionTree> evaluator,
            MetaOptimizationGenotype hyperParameters)
        {
            var creator = new ProbabilisticTreeCreator();
            var crossover = SelectCrossover(hyperParameters);
            var mutator = SelectMutator(hyperParameters);
            var selector = TournamentSelector.For(problem, tournamentSize: 3);
            var refiner = new NumericParameterFittingRefiner { MaximumIterations = 5 };
            var populationSize = hyperParameters.Part2[0];
            var mutationRate = hyperParameters.Part1[0];
            IAlgorithm<ExpressionTree, PopulationState<ExpressionTree>> algorithm = ChildAlgorithmKind switch
            {
                AutoEcChildAlgorithmKind.HypermutationGeneticAlgorithm => HypermutationGeneticAlgorithm.Create<ExpressionTree,
                    ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(creator, crossover, mutator, mutationRate,
                    HypermutationRate, HypermutationDuration, selector, populationSize, evaluator, refiner: refiner),
                AutoEcChildAlgorithmKind.ChangeTriggeredRandomImmigrantGeneticAlgorithm =>
                    ChangeTriggeredRandomImmigrantGeneticAlgorithm.Create<ExpressionTree, ExpressionTreeSearchSpace,
                        ConceptDriftSymbolicRegressionProblem>(creator, crossover, mutator, mutationRate, ChangeTriggeredImmigrantRate,
                        selector, populationSize, evaluator, refiner: refiner),
                _ => GeneticAlgorithm.Create(creator, crossover, mutator, selector, evaluator,
                    populationSize: populationSize, mutationRate: mutationRate, refiner: refiner)
            };
            return new RegressionRaceStartAlgorithm(algorithm, evaluator, refiner);
        }
    }

    private sealed class CurrentConceptTargetProvider : IGroundTruthRegressorProvider<ConceptDriftSymbolicRegressionProblem>
    {
        public IRegressor GetGroundTruth(ConceptDriftSymbolicRegressionProblem problem) => problem.CurrentTarget.ToRegressor();
    }

    // Racing restarts contenders with a merged population whose scores belong to the completed epoch. Refresh before
    // the child selects parents, while letting racing apply environment updates after completed generations as usual.
    private sealed record RegressionRaceStartAlgorithm(
        IAlgorithm<ExpressionTree, PopulationState<ExpressionTree>> ChildAlgorithm,
        IOperator<Evaluation, ExpressionTree> Evaluator, IOperator<Refinement, ExpressionTree> Refiner)
        : Algorithm<RegressionRaceStartAlgorithm, ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>
    {
        public static Parameter<RegressionRaceStartAlgorithm, IAlgorithm<ExpressionTree, PopulationState<ExpressionTree>>> ChildAlgorithmParameter { get; } =
            new(nameof(ChildAlgorithm), static algorithm => algorithm.ChildAlgorithm, static (algorithm, value) => algorithm with { ChildAlgorithm = value });
        public static Parameter<RegressionRaceStartAlgorithm, IOperator<Evaluation, ExpressionTree>> EvaluatorParameter { get; } =
            new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });
        public static Parameter<RegressionRaceStartAlgorithm, IOperator<Refinement, ExpressionTree>> RefinerParameter { get; } =
            new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });
        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), ChildAlgorithmParameter, EvaluatorParameter, RefinerParameter];
        protected override IAlgorithmExecutor<PopulationState<ExpressionTree>> CreateExecutor(ResolutionScope<ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>> scope) =>
            new Execution(scope.Resolve(ChildAlgorithm), scope.Resolve(Evaluator), scope.Resolve(Refiner), scope.Problem);

        private sealed class Execution(IAlgorithmExecutor<PopulationState<ExpressionTree>> child,
            IEvaluationExecutor<ExpressionTree> evaluator, IRefinementExecutor<ExpressionTree> refiner, ConceptDriftSymbolicRegressionProblem problem)
            : AlgorithmExecutor<PopulationState<ExpressionTree>>
        {
            public override async IAsyncEnumerable<PopulationState<ExpressionTree>> RunStreamingAsync(
                IRandomNumberGenerator random,
                PopulationState<ExpressionTree>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                ct.ThrowIfCancellationRequested();
                if (initialState is not null)
                {
                    var candidates = refiner.Refine(initialState.Population.Candidates.ToArray(), random);
                    var objectives = evaluator.Evaluate(candidates, random);
                    initialState = initialState with { Population = Population.From(candidates.ToEvaluated(objectives)) };
                }
                await foreach (var state in child.RunStreamingAsync(random, initialState, ct))
                    yield return state;
            }
        }
    }
}
