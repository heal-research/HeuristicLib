using System.Collections.Concurrent;
using System.Text.Json;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    // Experiment switches. Empty families means the full matrix; use full traces only for diagnostic runs.
    private const bool MatrixLowFootprint = true;
    private static readonly int[] MatrixEpochLengths = [500, 1000, 2000];
    private static readonly string[] MatrixProblemFamilies = ["activated-tsp"];
    private const int MatrixProblemSeedRoot = 30240;
    private const int MatrixRunSeedRoot = 123;
    private const int PrototypeProblemSeedRoot = 2024;
    private const int PrototypeRunSeedRoot = 123;
    // The same problem/repetition seeds are paired across algorithm and racer variants.
    private const int InstanceSeedStride = 100;
    private const int MatrixRegressionSampleCount = 128;
    private const double MatrixRegressionNoiseStandardDeviation = 1;
    private static readonly RegressionScaffoldConfig[] MatrixScaffoldRegressionConfigs =
    [
        new("friedman-abrupt-control", RegressionTargetStructure.Friedman),
        new("friedman-incremental", RegressionTargetStructure.Friedman, TransitionEpochs: 1, EpochsPerConcept: 1),
        new("friedman-distractors", RegressionTargetStructure.Friedman, IrrelevantFeatureCount: 20),
        new("oscillatory-product-abrupt", RegressionTargetStructure.OscillatoryProduct),
        new("saturating-interaction-abrupt", RegressionTargetStructure.SaturatingInteraction)
    ];

    private const int PrototypeRepetitions = 10;
    private const int PrototypeTargetEpochChanges = 300;
    private const int PrototypeEpochLength = 500;
    private static readonly string[] PrototypeTspFiles =
    [
        "burma14.tsp", "bayg29.tsp", "bays29.tsp", "att48.tsp", "berlin52.tsp", "kroA100.tsp", "kroB150.tsp",
        "pr299.tsp"
    ];
    private static readonly int[] PrototypeRacerVariants = [1, 2];

    private const int MatrixScaffoldRepetitions = 10;
    private static readonly int[] MatrixScaffoldRacerVariants = [1, 2];
    private static readonly string[] MatrixScaffoldTspFiles =
    [
        "burma14.tsp", "bayg29.tsp", "att48.tsp", "kroA100.tsp", "kroB150.tsp", "pr299.tsp"
    ];
    private static readonly string[] MatrixScaffoldQapFiles =
    [
        "chr12a.dat", "had12.dat", "nug12.dat", "chr15a.dat", "dre15.dat", "chr18a.dat", "nug20.dat",
        "tai20a.dat", "nug30.dat", "tai40a.dat", "sko56.dat"
    ];
    private static readonly MovingPeaksScaffoldConfig[] MatrixScaffoldMovingPeaksConfigs =
    [
        new("scenario2-static", MovingPeaksDefaults.Scenario2_Static()),
        new("scenario2-canonical", MovingPeaksDefaults.Scenario2()),
        new("scenario2-low-shift", MovingPeaksDefaults.Scenario2() with { ShiftSeverity = 0.25 }),
        new("scenario2-high-shift", MovingPeaksDefaults.Scenario2() with { ShiftSeverity = 2.0 }),
        new("scenario2-many-peaks", MovingPeaksDefaults.Scenario2() with { NumberOfPeaks = 20 }),
        new("scenario2-10d", MovingPeaksDefaults.Scenario2() with { Dimension = 10 })
    ];
    private static readonly AutoEcChildAlgorithmKind[] MatrixScaffoldAlgorithmVariants =
    [
        AutoEcChildAlgorithmKind.GeneticAlgorithm,
        AutoEcChildAlgorithmKind.HypermutationGeneticAlgorithm,
        AutoEcChildAlgorithmKind.ChangeTriggeredRandomImmigrantGeneticAlgorithm
    ];

    private sealed record PrototypeRunSpec(string TspFile, int InstanceIndex, int Repetition, int NoRacers);

    private sealed record MatrixScaffoldRunSpec(
        string ProblemKey,
        int ProblemIndex,
        string InstanceKey,
        int Repetition,
        int NoRacers,
        AutoEcChildAlgorithmKind AlgorithmKind,
        string? TspFile = null,
        string? QapFile = null,
        MovingPeaksParameters? MovingPeaksParameters = null,
        RegressionScaffoldConfig? Regression = null);

    private sealed record MatrixProblemSpec(string ProblemKey, string InstanceKey, string? TspFile = null,
        string? QapFile = null, MovingPeaksParameters? MovingPeaksParameters = null, RegressionScaffoldConfig? Regression = null);

    private sealed record MovingPeaksScaffoldConfig(string Key, MovingPeaksParameters Parameters);

    [Fact]
    public async Task DynamicRacingGa_OnActivatedTsp_WritesPaperPrototypeResults()
    {
        var concordePath = FindLocalFile("for_Agent", "Concorde", "executablescygwin", "concorde.exe");
        if (concordePath is null)
            return;

        var tspFiles = PrototypeTspFiles.Select(name => FindLocalFile("tsp", name))
                                        .Where(path => path is not null)
                                        .Select(path => path!)
                                        .ToArray();
        if (tspFiles.Length == 0)
            return;

        var batchName = $"activated-tsp-prototype-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}";
        var outputDirectory = Path.Combine(FindRepositoryRoot(), "artifacts", "autoec-paper-results", batchName);
        var runsDirectory = Path.Combine(outputDirectory, "runs");
        Directory.CreateDirectory(runsDirectory);

        var workItems = (
            from instance in tspFiles.Select((path, index) => new
            {
                path,
                index
            })
            from repetition in Enumerable.Range(0, PrototypeRepetitions)
            from noRacers in PrototypeRacerVariants
            select new PrototypeRunSpec(instance.path, instance.index, repetition, noRacers)
        ).ToArray();
        var manifestRuns = new ConcurrentBag<AutoEcScenarioBatchRun>();
        await Parallel.ForEachAsync(
            workItems,
            TestContext.Current.CancellationToken,
            async (workItem, cancellationToken) =>
            {
                var problemSeed = PrototypeProblemSeedRoot + workItem.InstanceIndex * InstanceSeedStride + workItem.Repetition;
                var runSeed = PrototypeRunSeedRoot + workItem.InstanceIndex * InstanceSeedStride + workItem.Repetition;
                var scenario = new ActivatedTspAutoEcScenario(
                    workItem.TspFile,
                    concordePath,
                    problemSeed,
                    runSeed,
                    targetEpochChanges: PrototypeTargetEpochChanges,
                    scenarioName: $"activated-tsp-auto-ec-prototype-r{workItem.NoRacers}",
                    noRacers: workItem.NoRacers,
                    epochLength: PrototypeEpochLength);
                var result = await RunScenario(scenario);
                AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 1, minBbcpChanges: 1);

                var fileName = BuildRunFileName(
                    result.Input.Problem.Kind,
                    result.Input.Problem.Instance ?? Path.GetFileNameWithoutExtension(workItem.TspFile),
                    result.Input.BaseAlgorithm.Kind,
                    workItem.Repetition,
                    $"racers-{workItem.NoRacers}");
                var relativeFile = Path.Combine("runs", fileName);
                var outputFile = Path.Combine(runsDirectory, fileName);
                if (File.Exists(outputFile))
                {
                    throw new IOException("Refusing to overwrite existing run result file: " + outputFile);
                }

                await File.WriteAllTextAsync(
                    outputFile,
                    JsonSerializer.Serialize(result, JsonOptions),
                    cancellationToken);
                manifestRuns.Add(new AutoEcScenarioBatchRun(
                    result.Input.ScenarioName,
                    result.Input.Problem.Instance ?? Path.GetFileName(workItem.TspFile),
                    workItem.Repetition,
                    result.Input.Seeds.ProblemSeed,
                    result.Input.Seeds.RunSeed,
                    relativeFile.Replace(Path.DirectorySeparatorChar, '/')));
            });
        var orderedManifestRuns = manifestRuns
                                  .OrderBy(run => run.ProblemInstance)
                                  .ThenBy(run => run.Repetition)
                                  .ThenBy(run => run.ScenarioName)
                                  .ToArray();

        var manifest = new AutoEcScenarioBatchManifest(
            "auto-ec-scenario-batch/v1",
            batchName,
            DateTimeOffset.UtcNow,
            orderedManifestRuns.Length,
            orderedManifestRuns);
        await File.WriteAllTextAsync(
            Path.Combine(outputDirectory, "manifest.json"),
            JsonSerializer.Serialize(manifest, JsonOptions),
            TestContext.Current.CancellationToken);

        orderedManifestRuns.Length.ShouldBe(tspFiles.Length * PrototypeRepetitions * PrototypeRacerVariants.Length);
    }

    [Fact]
    public async Task DynamicRacingMatrix_WritesPaperScaffoldResults()
    {
        var concordePath = FindLocalFile("for_Agent", "Concorde", "executablescygwin", "concorde.exe");
        var tspFiles = MatrixScaffoldTspFiles.Select(name => FindLocalFile("tsp", name))
                                             .Where(file => file is not null)
                                             .Cast<string>()
                                             .ToArray();
        var qapFiles = MatrixScaffoldQapFiles.Select(FindLocalQapFile)
                                             .Where(file => file is not null)
                                             .Cast<string>()
                                             .ToArray();
        foreach (var epochLength in MatrixEpochLengths.Distinct())
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(epochLength);
            await RunMatrixBatch(tspFiles, qapFiles, concordePath, epochLength);
        }
    }

    private static async Task RunMatrixBatch(string[] tspFiles, string[] qapFiles, string? concordePath, int epochLength)
    {
        var mode = MatrixLowFootprint ? "compact" : "full";
        var batchName = $"auto-ec-matrix-scaffold-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-epoch-{epochLength}-{mode}-{Guid.NewGuid():N}";
        var outputDirectory = Path.Combine(FindRepositoryRoot(), "artifacts", "autoec-paper-results", batchName);
        var runsDirectory = Path.Combine(outputDirectory, "runs");
        Directory.CreateDirectory(runsDirectory);
        var manifestRuns = new ConcurrentBag<AutoEcScenarioBatchRun>();
        var workItems = SelectMatrixWorkItems(tspFiles, qapFiles, MatrixProblemFamilies);
        workItems.Length.ShouldBeGreaterThan(0);
        var instances = await ArchiveRegressionInstances(workItems, outputDirectory, TestContext.Current.CancellationToken);
        var context = new ExperimentContext(manifestRuns, concordePath, runsDirectory, outputDirectory, batchName, instances,
            EpochLength: epochLength, LowFootprint: MatrixLowFootprint);

        await Parallel.ForEachAsync(
            workItems,
            TestContext.Current.CancellationToken,
            async (workItem, cancellationToken) =>
            {
                var (problemSeed, runSeed) = MatrixSeeds(workItem);
                await RunAndWriteScenario(workItem, problemSeed, runSeed, context, cancellationToken);
            });

        await WriteManifest(workItems, context, TestContext.Current.CancellationToken);
    }

    private static MatrixScaffoldRunSpec[] SelectMatrixWorkItems(IReadOnlyList<string> tspFiles,
        IReadOnlyList<string> qapFiles, IReadOnlyList<string> families)
    {
        string[] knownFamilies = ["moving-peaks", "interpolated-qap", "activated-tsp", "concept-drift-symreg"];
        foreach (var family in families)
            if (!knownFamilies.Contains(family))
                throw new ArgumentException($"Unknown matrix family '{family}'.", nameof(families));
        // Filter after assigning seed slots so a focused study retains the full matrix's paired seeds.
        return CreateMatrixWorkItems(tspFiles, qapFiles)
            .Where(item => families.Count == 0 || families.Contains(item.ProblemKey)).ToArray();
    }

    private static MatrixScaffoldRunSpec[] CreateMatrixWorkItems(IReadOnlyList<string> tspFiles, IReadOnlyList<string> qapFiles)
    {
        var problems = new List<MatrixProblemSpec>
        {
            new("concept-drift-symreg", MatrixScaffoldRegressionConfigs[0].Key, Regression: MatrixScaffoldRegressionConfigs[0])
        };
        problems.AddRange(MatrixScaffoldMovingPeaksConfigs.Select(config =>
            new MatrixProblemSpec("moving-peaks", config.Key, MovingPeaksParameters: config.Parameters)));
        problems.AddRange(qapFiles.Select(file => new MatrixProblemSpec("interpolated-qap", Path.GetFileNameWithoutExtension(file), QapFile: file)));
        problems.AddRange(tspFiles.Select(file => new MatrixProblemSpec("activated-tsp", Path.GetFileNameWithoutExtension(file), TspFile: file)));
        problems.AddRange(MatrixScaffoldRegressionConfigs.Skip(1).Select(config =>
            new MatrixProblemSpec("concept-drift-symreg", config.Key, Regression: config)));

        // Keep other families' original seed slots; all regression variants share inputs/noise within a repetition.
        return (from item in problems.Select((problem, index) => new { Problem = problem, SeedIndex = problem.Regression is null ? index : 0 })
                from algorithmKind in MatrixScaffoldAlgorithmVariants
                from noRacers in MatrixScaffoldRacerVariants
                from repetition in Enumerable.Range(0, MatrixScaffoldRepetitions)
                select new MatrixScaffoldRunSpec(item.Problem.ProblemKey, item.SeedIndex, item.Problem.InstanceKey,
                    repetition, noRacers, algorithmKind, item.Problem.TspFile, item.Problem.QapFile,
                    item.Problem.MovingPeaksParameters, item.Problem.Regression)).ToArray();
    }

    private static (int ProblemSeed, int RunSeed) MatrixSeeds(MatrixScaffoldRunSpec item) =>
        (MatrixProblemSeedRoot + item.ProblemIndex * InstanceSeedStride + item.Repetition,
            MatrixRunSeedRoot + item.ProblemIndex * InstanceSeedStride + item.Repetition);

    private static string RegressionInstanceFile(string instanceKey, int seed) =>
        $"instances/{SanitizeFileName(instanceKey)}_seed-{seed}.json";

    private static async Task<IReadOnlyDictionary<(string Key, int Seed), DynamicRegressionInstance>> ArchiveRegressionInstances(
        IReadOnlyList<MatrixScaffoldRunSpec> workItems, string outputDirectory, CancellationToken cancellationToken)
    {
        var instances = new Dictionary<(string Key, int Seed), DynamicRegressionInstance>();
        foreach (var item in workItems.Where(item => item.Regression is not null)
                     .DistinctBy(item => (item.InstanceKey, MatrixSeeds(item).ProblemSeed)))
        {
            var seed = MatrixSeeds(item).ProblemSeed;
            var instance = item.Regression!.CreateInstance(seed);
            var relativeFile = RegressionInstanceFile(item.InstanceKey, seed);
            var path = Path.Combine(outputDirectory, relativeFile);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path))
                throw new IOException("Refusing to overwrite existing regression instance: " + path);
            await File.WriteAllTextAsync(path, DynamicRegressionInstanceJson.Serialize(instance), cancellationToken);
            instances.Add((item.InstanceKey, seed), instance);
        }
        return instances;
    }

    private record ExperimentContext(
        ConcurrentBag<AutoEcScenarioBatchRun> ManifestRuns,
        string? ConcordePath,
        string RunsDirectory,
        string OutputDirectory,
        string BatchName,
        IReadOnlyDictionary<(string Key, int Seed), DynamicRegressionInstance> RegressionInstances,
        int TargetEpochChanges = MatrixScaffoldTargetEpochChanges,
        int EpochLength = MatrixScaffoldEpochLength,
        bool LowFootprint = false);

    private static async Task WriteManifest(
        MatrixScaffoldRunSpec[] workItems,
        ExperimentContext context,
        CancellationToken cancellationToken)
    {
        var orderedManifestRuns = context.ManifestRuns
                                         .OrderBy(run => run.ProblemInstance)
                                         .ThenBy(run => run.Repetition)
                                         .ThenBy(run => run.ScenarioName)
                                         .ToArray();
        var manifest = new AutoEcScenarioBatchManifest(
            "auto-ec-scenario-batch/v1",
            context.BatchName,
            DateTimeOffset.UtcNow,
            orderedManifestRuns.Length,
            orderedManifestRuns,
            new AutoEcExperimentDescription(context.EpochLength, context.TargetEpochChanges, context.LowFootprint,
                workItems.Select(item => item.ProblemKey).Distinct().Order().ToArray()));
        await File.WriteAllTextAsync(
            Path.Combine(context.OutputDirectory, "manifest.json"),
            JsonSerializer.Serialize(manifest, JsonOptions),
            cancellationToken);

        orderedManifestRuns.Length.ShouldBe(workItems.Length);
    }

    private static async Task RunScenarioAndWriteResult<TCandidate, TSearchSpace, TProblem>(
        AutoEcPaperScenario<TCandidate, TSearchSpace, TProblem> scenario,
        MatrixScaffoldRunSpec workItem,
        ExperimentContext context,
        CancellationToken cancellationToken)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        var result = await RunScenario(scenario, lowFootprint: context.LowFootprint);
        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 1, minBbcpChanges: 1);

        var fileName = BuildRunFileName(
            result.Input.Problem.Kind,
            result.Input.Problem.Instance ?? workItem.InstanceKey,
            result.Input.BaseAlgorithm.Kind,
            workItem.Repetition,
            $"racers-{workItem.NoRacers}");
        var relativeFile = Path.Combine("runs", fileName);
        var outputFile = Path.Combine(context.RunsDirectory, fileName);
        if (File.Exists(outputFile))
        {
            throw new IOException("Refusing to overwrite existing run result file: " + outputFile);
        }

        await File.WriteAllTextAsync(
            outputFile,
            JsonSerializer.Serialize(result, JsonOptions),
            cancellationToken);
        context.ManifestRuns.Add(new AutoEcScenarioBatchRun(
            result.Input.ScenarioName,
            result.Input.Problem.Instance ?? workItem.ProblemKey,
            workItem.Repetition,
            result.Input.Seeds.ProblemSeed,
            result.Input.Seeds.RunSeed,
            relativeFile.Replace(Path.DirectorySeparatorChar, '/')));
    }

    private static async Task RunAndWriteScenario(MatrixScaffoldRunSpec workItem,
                                                  int problemSeed,
                                                  int runSeed,
                                                  ExperimentContext context,
                                                  CancellationToken cancellationToken)
    {
        switch (workItem.ProblemKey)
        {
            case "moving-peaks":
                await RunScenarioAndWriteResult(
                    new MovingPeaksAutoEcScenario(
                        workItem.AlgorithmKind,
                        problemSeed,
                        runSeed,
                        targetEpochChanges: context.TargetEpochChanges,
                        noRacers: workItem.NoRacers,
                        epochLength: context.EpochLength,
                        instanceKey: workItem.InstanceKey,
                        parameters: workItem.MovingPeaksParameters),
                    workItem, context, cancellationToken);
                break;
            case "interpolated-qap":
                await RunScenarioAndWriteResult(
                    new InterpolatedQapAutoEcScenario(
                        workItem.AlgorithmKind,
                        problemSeed,
                        runSeed,
                        targetEpochChanges: context.TargetEpochChanges,
                        noRacers: workItem.NoRacers,
                        epochLength: context.EpochLength,
                        instanceKey: workItem.InstanceKey,
                        qapFile: workItem.QapFile),
                    workItem, context, cancellationToken);
                break;
            case "concept-drift-symreg":
                await RunScenarioAndWriteResult(
                    new ConceptDriftSymRegAutoEcScenario(
                        context.RegressionInstances[(workItem.InstanceKey, problemSeed)],
                        workItem.AlgorithmKind,
                        runSeed: runSeed,
                        noRacers: workItem.NoRacers,
                        targetEpochChanges: context.TargetEpochChanges,
                        epochLength: context.EpochLength,
                        instanceFile: RegressionInstanceFile(workItem.InstanceKey, problemSeed)),
                    workItem, context, cancellationToken);
                break;
            case "activated-tsp":
                if (workItem.TspFile is null)
                    throw new InvalidOperationException("Activated TSP matrix run requires TSP data.");

                await RunScenarioAndWriteResult(
                    new ActivatedTspAutoEcScenario(
                        workItem.TspFile,
                        context.ConcordePath,
                        problemSeed,
                        runSeed,
                        targetEpochChanges: context.TargetEpochChanges,
                        noRacers: workItem.NoRacers,
                        epochLength: context.EpochLength,
                        childAlgorithmKind: workItem.AlgorithmKind),
                    workItem, context, cancellationToken);
                break;
            default:
                throw new InvalidOperationException($"Unknown matrix scaffold problem key '{workItem.ProblemKey}'.");
        }
    }

    private static string? FindLocalQapFile(string fileName) =>
        FindLocalFile("qap", fileName)
        ?? FindLocalFile("qaplib", fileName)
        ?? FindLocalFile("QAPLIB", fileName);

    private static string BuildRunFileName(
        string problemKind,
        string problemInstance,
        string baseAlgorithm,
        int repetition,
        string? qualifier = null)
    {
        var parts =
            new[] { problemKind, problemInstance, baseAlgorithm, qualifier, $"rep-{repetition:00}" }.Where(part =>
                !string.IsNullOrWhiteSpace(part));

        return SanitizeFileName(string.Join("_", parts)) + ".json";
    }

    private static string SanitizeFileName(string value)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        return string.Concat(value.Select(c => invalidCharacters.Contains(c) ? '_' : c));
    }
}
