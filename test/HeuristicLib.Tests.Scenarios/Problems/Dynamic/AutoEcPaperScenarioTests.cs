using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.SearchSpaces;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;
using UniformOnePositionMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformOnePositionMutator;

namespace HEAL.HeuristicLib.Tests.Scenarios.Problems.Dynamic;

public class AutoEcPaperScenarioTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task RunUntilEpochChanges_CountsAppliedUpdatesFromItsStartingEpoch(int updatesPerMove)
    {
        using var problem = CreateMovingPeaksProblem();
        for (var epoch = 0; epoch < 3; epoch++)
            problem.UpdateOnce();
        var moves = 0;
        var disposed = false;

        var finalState = await RunUntilEpochChanges(AdvanceEpochs(), problem, 2, TestContext.Current.CancellationToken);

        var expectedMoves = updatesPerMove == 1 ? 2 : 1;
        moves.ShouldBe(expectedMoves);
        finalState.ShouldBe($"move {expectedMoves}");
        problem.CurrentEpoch.ShouldBe(3 + expectedMoves * updatesPerMove);
        disposed.ShouldBeTrue();

        async IAsyncEnumerable<string> AdvanceEpochs()
        {
            try
            {
                for (var move = 0; move < 3; move++)
                {
                    moves++;
                    for (var update = 0; update < updatesPerMove; update++)
                        problem.UpdateOnce();
                    yield return $"move {moves}";
                    await Task.CompletedTask;
                }
            }
            finally
            {
                disposed = true;
            }
        }
    }

    [Fact]
    public async Task DynamicRacingGa_OnActivatedTsp_UsesPaperLikeScenario()
    {
        var tspFile = FindLocalFile("tsp", "eil51.tsp");
        var concordePath = FindLocalFile("for_Agent", "Concorde", "executablescygwin", "concorde.exe");
        if (tspFile is null || concordePath is null)
        {
            Assert.Skip("Needs the local files tsp/eil51.tsp and for_Agent/Concorde/executablescygwin/concorde.exe in a parent directory of the test output.");
        }

        const int targetEpochChanges = 50;
        var tspData = TsplibTspInstanceProvider.LoadData(tspFile).ToDistanceMatrixData();
        var problem = new ActivatedTravelingSalesmanProblem(
            tspData,
            RandomNumberGenerator.Create(2024),
            activationProb: 0.7,
            switchProbability: 0.25,
            new EvaluationCountSchedule(120),
            UpdatePolicy.AfterEachBatchEvaluation);
        var metaSpace = CreateTspHyperParameterSearchSpace();
        var metaCreator = metaSpace.CombineCreators(
            new UniformDistributedCreator(),
            new Encodings.IntegerVectors.UniformDistributedCreator());
        var metaMutator = metaSpace.CombineMutator(
            new GaussianMutator(mutationRate: 1.0, mutationStrength: 0.1),
            new UniformOnePositionMutator());
        IOperator<Evaluation, Permutation> evaluator = problem.CreateEvaluator().ScaledToDynamicBestKnown(
            new ActivatedTravelingSalesmanExactBestKnownProvider(
                new ConcordeTravelingSalesmanExactSolver(concordePath)));
        var epoch = Clock.FromEpoch(problem);
        var qualityCurve = evaluator.Invocations.Trace(o => o.Candidates.ToEvaluated(o.ObjectiveVectors).Best(o.Problem.Objective), [epoch]);
        var bbcp =
            new BestBeforeChangePerformanceAnalyzer<Permutation, PermutationSearchSpace,
                ActivatedTravelingSalesmanProblem>(
                [evaluator]);
        var analyzed = evaluator.Substitute(qualityCurve, bbcp);

        var racing = new DynamicRacingAlgorithm<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem,
            PopulationState<Permutation>,
            GeneticAlgorithm<Permutation>>(
            metaSpace,
            metaCreator,
            metaMutator,
            new BestPopulationStateMerger<Permutation>(),
            candidate => CreatePermutationGa(problem, analyzed, candidate),
            algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = 1,
            EarlyTerminationStrength = 0.0,
            HallOfFameStrength = 0.25,
            ModelObservationInterval = 10
        };

        var run = racing.CreateRun(problem, RandomNumberGenerator.Create(123));

        var finalState = await RunUntilEpochChanges(
            run.Stream(cancellationToken: TestContext.Current.CancellationToken),
            problem, targetEpochChanges, TestContext.Current.CancellationToken);
        finalState.Population.EvaluatedCandidates.Count.ShouldBeGreaterThan(0);
        finalState.Population.EvaluatedCandidates.ShouldAllBe(candidate =>
            problem.SearchSpace.Contains(candidate.Candidate));
        run.Result(qualityCurve).By(epoch).Select(point => point.Time).Distinct().Count().ShouldBeGreaterThanOrEqualTo(2);
        run.Result(bbcp).BestBeforeChange.Count.ShouldBeGreaterThanOrEqualTo(1);
        double.IsFinite(run.Result(bbcp).Performance).ShouldBeTrue();
    }

    [Fact]
    public async Task DynamicRacingGa_OnMovingPeaks_ProducesPaperExperimentSignals()
    {
        const int targetEpochChanges = 4;
        var problem = CreateMovingPeaksProblem();
        var metaSpace = CreateHyperParameterSearchSpace();
        var metaCreator = metaSpace.CombineCreators(
            new UniformDistributedCreator(),
            new Encodings.IntegerVectors.UniformDistributedCreator());
        var metaMutator = metaSpace.CombineMutator(
            new GaussianMutator(mutationRate: 1.0, mutationStrength: 0.15),
            new UniformOnePositionMutator());
        IOperator<Evaluation, RealVector> evaluator = problem.CreateEvaluator();
        var epoch = Clock.FromEpoch(problem);
        var qualityCurve = evaluator.Invocations.Trace(o => o.Candidates.ToEvaluated(o.ObjectiveVectors).Best(o.Problem.Objective), [epoch]);
        var bbcp =
            new BestBeforeChangePerformanceAnalyzer<RealVector, BoundedRealVectorSearchSpace, MovingPeaksProblem>(
                [evaluator]);
        var analyzed = evaluator.Substitute(qualityCurve, bbcp);

        var racing = new DynamicRacingAlgorithm<RealVector, BoundedRealVectorSearchSpace, MovingPeaksProblem,
            PopulationState<RealVector>, GeneticAlgorithm<RealVector>>(
            metaSpace,
            metaCreator,
            metaMutator,
            new BestPopulationStateMerger<RealVector>(),
            candidate => CreateGa(problem, analyzed, candidate),
            algorithm => algorithm.Evaluator)
        {
            NoRacers = 2,
            BurnInEpochs = 1,
            EarlyTerminationStrength = 0.0,
            HallOfFameStrength = 0.25,
            ModelObservationInterval = 10
        };

        var run = racing.CreateRun(problem, RandomNumberGenerator.Create(123));

        var finalState = await RunUntilEpochChanges(
            run.Stream(cancellationToken: TestContext.Current.CancellationToken),
            problem, targetEpochChanges, TestContext.Current.CancellationToken);
        finalState.Population.EvaluatedCandidates.Count.ShouldBeGreaterThan(0);
        finalState.Population.EvaluatedCandidates.ShouldAllBe(candidate =>
            problem.SearchSpace.Contains(candidate.Candidate));
        run.Result(qualityCurve).SampleCount.ShouldBeGreaterThanOrEqualTo(3);
        run.Result(qualityCurve).By(epoch).Select(point => point.Time).Distinct().Count().ShouldBeGreaterThanOrEqualTo(3);
        run.Result(bbcp).BestBeforeChange.Count.ShouldBeGreaterThanOrEqualTo(2);
        double.IsFinite(run.Result(bbcp).Performance).ShouldBeTrue();
    }

    private static async Task<TSearchState> RunUntilEpochChanges<TProblem, TCandidate, TSearchSpace, TSearchState>(
        IAsyncEnumerable<TSearchState> stream,
        DynamicProblem<TProblem, TCandidate, TSearchSpace> problem,
        int epochChanges,
        CancellationToken cancellationToken)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TSearchState : class
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(epochChanges);

        var initialEpoch = problem.CurrentEpoch;
        TSearchState? finalState = null;
        await using var enumerator = stream.GetAsyncEnumerator(cancellationToken);
        while (problem.CurrentEpoch - initialEpoch < epochChanges)
        {
            var hasNext = await enumerator.MoveNextAsync();
            hasNext.ShouldBeTrue();
            finalState = enumerator.Current;
        }

        return finalState ?? throw new InvalidOperationException("The stream did not produce a state.");
    }

    private static MovingPeaksProblem CreateMovingPeaksProblem() =>
        new(new MovingPeaksParameters
        {
            Dimension = 2,
            NumberOfPeaks = 3,
            LowerBound = -5.0,
            UpperBound = 5.0,
            MinHeight = 20.0,
            MaxHeight = 80.0,
            MinWidth = 0.5,
            MaxWidth = 2.0,
            ShiftSeverity = 0.5,
            HeightSeverity = 2.0,
            WidthSeverity = 0.1
        },
            RandomNumberGenerator.Create(321),
            new EvaluationCountSchedule(30),
            UpdatePolicy.AfterEachBatchEvaluation);

    private static CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>
        CreateHyperParameterSearchSpace() =>
        new BoundedRealVectorSearchSpace(1, new RealVector(0.05), new RealVector(0.4))
            .CombinedWith<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>(
                new IntegerVectorSearchSpace(1, new IntegerVector(8), new IntegerVector(16)));

    private static CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>
        CreateTspHyperParameterSearchSpace() =>
        new BoundedRealVectorSearchSpace(1, new RealVector(0.01), new RealVector(0.2))
            .CombinedWith<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>(
                new IntegerVectorSearchSpace(1, new IntegerVector(20), new IntegerVector(60)));

    private static GeneticAlgorithm<Permutation>
        CreatePermutationGa(
            ActivatedTravelingSalesmanProblem problem,
            IOperator<Evaluation, Permutation> evaluator,
            CompositeGenotype<RealVector, IntegerVector> hyperParameters)
    {
        return new GeneticAlgorithm<Permutation>
        {
            Creator = new RandomPermutationCreator(),
            Crossover = new EdgeRecombinationCrossover(),
            Mutator = new InversionMutator(),
            MutationRate = hyperParameters.Part1[0],
            Selector = GeneralizedRankSelector.For(problem, pressure: 4.0),
            PopulationSize = hyperParameters.Part2[0],
            Elites = 1,
            Evaluator = evaluator
        };
    }

    private static GeneticAlgorithm<RealVector> CreateGa(
        MovingPeaksProblem problem,
        IOperator<Evaluation, RealVector> evaluator,
        CompositeGenotype<RealVector, IntegerVector> hyperParameters)
    {
        return new GeneticAlgorithm<RealVector>
        {
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SimulatedBinaryCrossover(),
            Mutator = new GaussianMutator(mutationRate: 1.0, mutationStrength: 0.5),
            MutationRate = hyperParameters.Part1[0],
            Selector = TournamentSelector.For(problem, tournamentSize: 2),
            PopulationSize = hyperParameters.Part2[0],
            Elites = 1,
            Evaluator = evaluator
        };
    }

    private static string? FindLocalFile(params string[] relativePathParts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(new[] { directory.FullName }.Concat(relativePathParts).ToArray());
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
