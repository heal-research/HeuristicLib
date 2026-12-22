#region experiment-tunable-imports
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.MetaOptimization;
using IntegerCreator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformDistributedCreator;
using IntegerMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformMutator;
using RealCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;
#endregion experiment-tunable-imports
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Execution;

public class ExperimentDocumentationSpecs
{
    [Fact]
    public async Task RepetitionShowsTheDistributionOfFinalQuality()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = CreateAlgorithm();
        var cancellationToken = TestContext.Current.CancellationToken;

        #region experiment-repeat
        var experiment = algorithm.Repeat(20);
        var results = await experiment.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 999), cancellationToken: cancellationToken);
        #endregion experiment-repeat

        #region experiment-summary
        double BestOf(PopulationState<RealVector> state)
        {
            var best = state.Population.EvaluatedCandidates
                .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;
            return best.ObjectiveVector[0];
        }

        var qualities = results.Select(result => BestOf(result.State)).Order().ToArray();
        var median = (qualities[(qualities.Length - 1) / 2] + qualities[qualities.Length / 2]) / 2;

        Console.WriteLine($"trials:  {qualities.Length}");
        Console.WriteLine($"best:    {qualities[0]:F4}");
        Console.WriteLine($"median:  {median:F4}");
        Console.WriteLine($"worst:   {qualities[^1]:F4}");
        Console.WriteLine($"reached below 0.01: {qualities.Count(quality => quality < 0.01)} of {qualities.Length}");
        #endregion experiment-summary

        qualities.Length.ShouldBe(20);
        qualities.ShouldAllBe(quality => double.IsFinite(quality));
        qualities[0].ShouldBeLessThan(qualities[^1]);

        // The page quotes this output.
        Math.Round(qualities[0], 4).ShouldBe(0.0004);
        Math.Round(median, 4).ShouldBe(0.0033);
        Math.Round(qualities[^1], 4).ShouldBe(2.9861);
        qualities.Count(quality => quality < 0.01).ShouldBe(11);
    }

    [Fact]
    public async Task GridSummaryGroupsTrialsByTheirTypedSettings()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = CreateAlgorithm();
        var cancellationToken = TestContext.Current.CancellationToken;
        double BestOf(PopulationState<RealVector> state)
        {
            var best = state.Population.EvaluatedCandidates
                .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;
            return best.ObjectiveVector[0];
        }

        #region experiment-grid
        var populationSize = GeneticAlgorithm<RealVector>.PopulationSizeParameter;
        var mutationRate = GeneticAlgorithm<RealVector>.MutationRateParameter;
        var grid = algorithm.AsParameterGrid()
            .VaryBy(populationSize, [50, 100, 200])
            .VaryBy("MutationRate", [0.1, 0.3])
            .VaryBy([0.05], (ga, fraction) => ga with { Elites = (int)(ga.PopulationSize * fraction) });

        var experiment = Experiment.Create(grid, repetitions: 5);
        var gridResults = await experiment.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 999), cancellationToken: cancellationToken);
        #endregion experiment-grid

        #region experiment-grid-summary
        var bySettings = gridResults.GroupBy(result => (
            PopulationSize: populationSize.Get(result.Trial.Algorithm),
            MutationRate: mutationRate.Get(result.Trial.Algorithm)));

        Console.WriteLine("population  mutation   median      best");
        foreach (var group in bySettings.OrderBy(group => group.Key.PopulationSize).ThenBy(group => group.Key.MutationRate))
        {
            var values = group.Select(result => BestOf(result.State)).Order().ToArray();
            var median = (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
            Console.WriteLine($"{group.Key.PopulationSize,10}{group.Key.MutationRate,10:F1}{median,9:F4}{values[0],10:F4}");
        }
        #endregion experiment-grid-summary

        bySettings.Count().ShouldBe(6);
        bySettings.ShouldAllBe(group => group.Count() == 5);

        // The page quotes this output as (median, best) per population size and mutation rate.
        var quoted = new Dictionary<(int, double), (double Median, double Best)>
        {
            [(50, 0.1)] = (1.0418, 0.0009),
            [(50, 0.3)] = (0.9950, 0.0000),
            [(100, 0.1)] = (0.9983, 0.0015),
            [(100, 0.3)] = (0.0001, 0.0000),
            [(200, 0.1)] = (0.0009, 0.0006),
            [(200, 0.3)] = (0.0000, 0.0000)
        };
        foreach (var group in bySettings)
        {
            var values = group.Select(result => BestOf(result.State)).Order().ToArray();
            var median = (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
            var expected = quoted[(group.Key.PopulationSize, group.Key.MutationRate)];
            Math.Round(median, 4).ShouldBe(expected.Median);
            Math.Round(values[0], 4).ShouldBe(expected.Best);
        }

        FigureData.Write("experiments-grid", new JsonObject
        {
            ["cells"] = new JsonArray([.. bySettings
                .OrderBy(group => group.Key.PopulationSize)
                .ThenBy(group => group.Key.MutationRate)
                .Select(group => (JsonNode?)new JsonObject
                {
                    ["populationSize"] = group.Key.PopulationSize,
                    ["mutationRate"] = group.Key.MutationRate,
                    ["trials"] = FigureData.Numbers(group.Select(result => BestOf(result.State)).Order())
                })])
        });
    }

    [Fact]
    public async Task ConcurrentTrialsCanBeProcessedAsTheyFinish()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var experiment = CreateAlgorithm().Repeat(4);
        var cancellationToken = TestContext.Current.CancellationToken;

        #region experiment-concurrency
        var run = experiment.CreateRun(problem, RandomNumberGenerator.Create(seed: 789), cancellationToken: cancellationToken);
        var tasks = run.StartTrials(maxDegreeOfParallelism: 4);

        await foreach (var completedTask in Task.WhenEach(tasks))
        {
            var (trial, _) = await completedTask;
            Console.WriteLine($"Finished problem {trial.ProblemPosition}, parameter candidate {trial.ParameterCandidateIndex}, repetition {trial.Repetition}");
        }
        #endregion experiment-concurrency

        tasks.Length.ShouldBe(4);
        tasks.ShouldAllBe(task => task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task APausedExperimentContinuesWithTheSameResults()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var testFunction = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        using var pauseRequested = new ManualResetEventSlim();
        var evaluations = 0;
        // Trials run ahead of the loop that shows them, so they could all end before the click. The two active trials get
        // enough evaluations for one first state and then wait for the click.
        var problem = FuncProblem.Create((RealVector candidate) =>
        {
            if (Interlocked.Increment(ref evaluations) > 2 * PopulationSize)
                pauseRequested.Wait(TimeSpan.FromSeconds(30), cancellationToken).ShouldBeTrue("The first state did not arrive.");
            return testFunction.TestFunction.Evaluate(candidate);
        }, testFunction.SearchSpace, testFunction.Objective);
        var experiment = CreateAlgorithm().Repeat(4);
        var pauseButton = new PauseButton();
        var shownStates = 0;
        IReadOnlyList<PopulationState<RealVector>>? finalStates = null;
        // The button is clicked when the first state arrives.
        void ShowProgress(int repetition, PopulationState<RealVector> state)
        {
            Console.WriteLine($"repetition {repetition}: best {Best(state):F4}");
            if (++shownStates == 1)
            {
                pauseButton.Click();
                pauseRequested.Set();
            }
        }
        void ShowResults<TTrial>(IReadOnlyList<(TTrial Trial, PopulationState<RealVector> State)> results) =>
            finalStates = [.. results.Select(result => result.State)];

        #region experiment-pause
        var run = experiment.CreateRun(problem, RandomNumberGenerator.Create(seed: 789), cancellationToken: cancellationToken);
        pauseButton.Clicked += run.RequestPause;

        await foreach (var (trial, state) in run.Stream(maxDegreeOfParallelism: 2))
            ShowProgress(trial.Repetition, state);

        if (run.LifecycleState == RunLifecycleState.Paused)
        {
            // Continues the paused trials, then starts the others.
            var results = await run.CompleteAsync(maxDegreeOfParallelism: 2);
            ShowResults(results);
        }
        #endregion experiment-pause

        // Pausing loses no state and does not change the results.
        var withoutPause = await experiment.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 789), maxDegreeOfParallelism: 2, cancellationToken: cancellationToken);
        finalStates.ShouldNotBeNull().Select(Best).ShouldBe(withoutPause.Select(result => Best(result.State)));
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task ATunableSearchesTheSettingsOfAnAlgorithmOrAnOperator()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = CreateAlgorithm();
        var cancellationToken = TestContext.Current.CancellationToken;
        double BestOf(PopulationState<RealVector> state)
        {
            var best = state.Population.EvaluatedCandidates
                .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;
            return best.ObjectiveVector[0];
        }

        #region experiment-tunable
        var tunable = algorithm.AsTunable()
            .VaryBy("MutationRate", ParameterRange.Between(0.0, 1.0))
            .VaryBy("Mutator.MutationStrength", ParameterRange.LogBetween(0.01, 1.0))
            .VaryBy("Elites", ParameterRange.Between(0, 5));

        var tuningProblem = tunable.AsProblem(problem.Objective, (ga, random, ct) =>
            BestOf(ga.RunToCompletion(problem, random, cancellationToken: ct)));
        #endregion experiment-tunable

        #region experiment-tunable-run
        var tuner = HillClimber.Create(
            creator: tuningProblem.SearchSpace.CombineCreators(new RealCreator(), new IntegerCreator()),
            mutator: tuningProblem.SearchSpace.CombineMutators(new PolynomialMutator(), new IntegerMutator()),
            batchSize: 4);
        tuner = tuner with { Evaluator = tuner.Evaluator.AsRepeated(5, ObjectiveVectorAggregation.Median) };

        var tuningResult = await tuner.TerminatedAfterIterations(10)
            .RunToCompletionAsync(tuningProblem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        var tuned = tunable.Decode(tuningResult.EvaluatedCandidate.Candidate);
        #endregion experiment-tunable-run

        #region experiment-tunable-check
        async Task<double> MedianOf(GeneticAlgorithm<RealVector> ga)
        {
            var results = await ga.Repeat(20).RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 999), cancellationToken: cancellationToken);
            var qualities = results.Select(result => BestOf(result.State)).Order().ToArray();
            return (qualities[9] + qualities[10]) / 2;
        }

        var before = await MedianOf(algorithm);
        var after = await MedianOf(tuned);
        var strength = ((GaussianMutator)tuned.Mutator).MutationStrength;

        Console.WriteLine($"mutation rate {tuned.MutationRate:F2}, strength {strength:F2}, elites {tuned.Elites}");
        Console.WriteLine($"median before: {before:F4}");
        Console.WriteLine($"median after:  {after:F4}");
        #endregion experiment-tunable-check

        // The page quotes this output.
        Math.Round(tuned.MutationRate, 2).ShouldBe(0.58);
        Math.Round(strength, 2).ShouldBe(0.01);
        tuned.Elites.ShouldBe(4);
        Math.Round(before, 4).ShouldBe(0.0033);
        Math.Round(after, 4).ShouldBe(0.0);

        #region experiment-tunable-operator
        var tunableMutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15).AsTunable()
            .VaryBy("MutationStrength", ParameterRange.LogBetween(0.01, 1.0))
            .VaryBy("Positions", ParameterRange.Between(1, 4));

        var mutatorProblem = tunableMutator.AsProblem(problem.Objective, (mutator, random, ct) =>
            BestOf((algorithm with { Mutator = mutator }).RunToCompletion(problem, random, cancellationToken: ct)));

        var mutatorResult = await tuner.TerminatedAfterIterations(10)
            .RunToCompletionAsync(mutatorProblem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        GaussianMutator tunedMutator = tunableMutator.Decode(mutatorResult.EvaluatedCandidate.Candidate);
        #endregion experiment-tunable-operator

        (await MedianOf(algorithm with { Mutator = tunedMutator })).ShouldBeLessThan(before);
    }

    private const int PopulationSize = 100;

    private sealed class PauseButton
    {
        public event Action? Clicked;

        public void Click() => Clicked?.Invoke();
    }

    private static double Best(PopulationState<RealVector> state) => state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);

    private static GeneticAlgorithm<RealVector> CreateAlgorithm()
    {
        return GeneticAlgorithm.Create(
            new RealCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            populationSize: PopulationSize,
            maximumGenerations: 100,
            mutationRate: 0.2);
    }
}
