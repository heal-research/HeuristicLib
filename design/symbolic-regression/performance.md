# Performance and migration evidence

[Overview](README.md) · [Implementation plan](implementation.md) · [Acceptance](acceptance.md)

## Reference for the ordinary path

The workload runs seven jobs against the existing implementation. The [scalar baseline](baseline.md#measurements) records their times, allocations, revision and hardware.

| Workload                        | Unit                        |
| ------------------------------- | --------------------------- |
| Compile                         | tree                        |
| Interpret with reused workspace | compiled tree over 500 rows |
| Evaluate with scaling           | tree over 500 rows          |
| Create                          | candidate                   |
| Cross                           | child                       |
| Mutate                          | child                       |
| GA with refinement              | run                         |

Use a 1,000-tree pool with 13,498 total nodes, maximum length 25 and depth 8, three double features, data seed 1, tree seed 5 and job seed 77. The small GA uses population 100, ten generations, mutation probability 0.25, tournament size three and up to ten refinement iterations. The [replay below](#replay-the-baseline) runs these jobs against the project in this checkout. The GA settings describe this benchmark only.

## Measurement protocol

- Rebuild both revisions in Release with the same SDK and machine. Report processor, runtime and SIMD width. Alternate warmed-up runs. Record the distribution, allocations and seed policy. Compare the same trees and observations. If generation changes, replay fixed fixtures as well as running the full search.
- Keep scaling identical. Separate compilation, repeated interpretation, scoring, variation and full runs. Measure new and aged populations. Target at most 5% scalar overhead and no extra bytes per ordinary node for unused optional capabilities. Investigate noise before attributing a regression to the new design.
- The allocation figures use process-wide counters for the last measured batch. It can include unrelated work. Measure retained node layout and path-copy costs separately.
- For [#24](https://github.com/heal-research/HeuristicLib/issues/24), compare grammar-aware creation, mutation and crossover with legacy behavior on population-sized batches across representative sizes. Measure validity, rejection and allocation alongside elapsed time. The ordinary baseline above cannot answer this comparison.

## Migration scope

The [scalar baseline](baseline.md#migration-sites) counts the bound sites and the matches of a syntax scan for the same names. Syntax matches are only leads. Resolve symbols before changing callers. Scan aliases, target-typed creation, saved text, documentation and interop separately.

Twenty-one earlier standalone probes completed successfully. They used different generations of the prototypes. No integrated speed, compatibility or correctness claim follows from those runs.

## Replay the baseline

Run the following PowerShell from the repository root with the selected .NET 10 SDK and the pre-overhaul API. It writes the C# workload below to a temporary file and references the local library. For a revision predating this chapter, read `performance.md` from the design checkout and resolve the project in the baseline checkout. The workload uses the namespaces of `main` at `97947ee34`. Revisions with the former namespaces need the workload of `d1f5a7343`.

````powershell
$project = (Resolve-Path 'src/HeuristicLib/HeuristicLib.csproj').Path
$doc = Get-Content 'design/symbolic-regression/performance.md' -Raw
$source = [regex]::Match($doc, '(?s)```csharp\s+(.*?)\r?\n```').Groups[1].Value
if (-not $source) { throw 'Baseline source missing' }
$probe = Join-Path ([IO.Path]::GetTempPath()) ("sr-" + [guid]::NewGuid() + ".cs")
"#:project $project`n$source" | Set-Content -LiteralPath $probe -Encoding utf8
dotnet run --file $probe -c Release -- (git rev-parse --short HEAD)
dotnet run --file $probe -c Release -- (git rev-parse --short HEAD) design/symbolic-regression/baseline/fixed-pool.tsv
````

Expect `pool=1000 totalNodes=13498 rows=500 source=seeded` on the reference revision and seven rows ending in `scenario1`. To compile, compute, evaluate, cross and mutate the [fixed pool](baseline.md#fixed-pool) instead of the trees this checkout draws, pass its path as the second argument. The `create` and `scenario1` workloads draw their own trees either way, and `mutate` still grows its replacement subtrees with this checkout. Record the actual revision and hardware with the output. Re-establish a local reference using the same build path on both sides. Preserve this workload when migrating the caller to new APIs. Since milestone 4, the search space has no constructor with separate operations and variables. To run the workload on such a revision, pass the symbols `[.. Symbols.DefaultOperations, Symbols.Variable(names), Symbols.Parameter()]` instead. They draw the same trees.

<details>
<summary>Scalar workload for the base revision</summary>

```csharp
using System.Diagnostics;
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.SymbolicRegression;

if (args.Length is not (1 or 2)) throw new ArgumentException("Pass a label and optionally the path of the fixed pool.");
var affinity = OperatingSystem.IsWindows() || OperatingSystem.IsLinux() ? $"0x{Process.GetCurrentProcess().ProcessorAffinity:X}" : "unknown";
Console.WriteLine($"runtime={Environment.Version} arch={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture} logicalCpus={Environment.ProcessorCount} simdDoubles={System.Numerics.Vector<double>.Count} affinity={affinity}");
var random = new Random(1);
const int count = 500;
var rows = new double[count, 3];
var y = new double[count];
for (var i = 0; i < count; i++)
{
    rows[i, 0] = 0.5 + 7.5 * random.NextDouble();
    rows[i, 1] = 0.1 + 19.9 * random.NextDouble();
    rows[i, 2] = 20 + 380 * random.NextDouble();
    y[i] = 0.45 * Math.Exp(-0.002 * rows[i, 2]) + 0.01 * rows[i, 0];
}

var data = new RegressionData(DataFrame.FromMatrix(["pressure", "speed", "temperature"], rows),
    new Series<double>("friction", y));
var space = new ExpressionTreeSearchSpace(25, 8, Symbols.DefaultOperations,
    (IReadOnlyList<string>)["pressure", "speed", "temperature"]);
var problem = new SymbolicRegressionProblem(data, Metrics.MSE, space, useLinearScaling: true);
var r = RandomNumberGenerator.Create(5);
// The jobs divide by 1,000 trees. The fixed pool must also have its recorded size.
var pool = args.Length == 2
    ? File.ReadLines(args[1]).Select(line => InfixExpressionParser.Parse(line.Split('\t')[0], space)).ToArray()
    : Enumerable.Range(0, 1000).Select(_ => new ProbabilisticTreeCreator().CreateCandidate(r, space)).ToArray();
if (pool.Length != 1000 || (args.Length == 2 && pool.Sum(t => t.Length) != 13498)) throw new InvalidOperationException("Unexpected pool size");
if (pool.Any(tree => !space.Contains(tree))) throw new InvalidOperationException("Invalid pool");
Console.WriteLine($"pool={pool.Length} totalNodes={pool.Sum(t => t.Length)} rows={count} source={(args.Length == 2 ? "fixed" : "seeded")}");
Console.WriteLine("commit workload median-us min-us allocated-B-last-batch-per-op");

long sink = 0;
var compiled = pool.Select(t => t.Compile()).ToArray();
var destination = new double[count];
var workspace = new double[compiled.Max(c => ExpressionInterpreter.GetWorkspaceLength(c, data.Inputs))];
var jobs = new (string Name, int Calls, Action<IRandomNumberGenerator> Run)[]
{
    ("compile", 1000, g =>
    {
        foreach (var t in pool) { GC.KeepAlive(t.Compile()); sink++; }
    }),
    ("compute", 1000, g =>
    {
        foreach (var c in compiled)
        {
            ExpressionInterpreter.Interpret(c, data.Inputs, destination, workspace);
            sink++;
        }
    }),
    ("evaluate", 1000, g => sink += problem.Evaluate(pool, g).Count),
    ("create", 20000, g =>
    {
        for (var i = 0; i < 20000; i++)
            sink += new ProbabilisticTreeCreator().CreateCandidate(g, space).Length;
    }),
    ("cross", 40000, g =>
    {
        for (var i = 0; i < 40000; i++)
            sink += new SubtreeCrossover().CrossParents(
                new Parents<ExpressionTree>(pool[i % 1000], pool[(i * 7 + 13) % 1000]), g, space).Length;
    }),
    ("mutate", 40000, g =>
    {
        for (var i = 0; i < 40000; i++)
            sink += new SubtreeMutator().MutateCandidate(pool[i % 1000], g, space).Length;
    }),
    ("scenario1", 1, g => sink += GeneticAlgorithm.Create(
        new RampedHalfAndHalfTreeCreator(), new SubtreeCrossover(),
        ChoosePerItemOperator.Create(new NodeReplacementMutator(), new SubtreeMutator(), new LocalPerturbationMutator()),
        refiner: new NumericParameterFittingRefiner { MaximumIterations = 10 },
        selector: TournamentSelector.For(problem, tournamentSize: 3),
        populationSize: 100, maximumGenerations: 10, mutationRate: 0.25)
        .RunToCompletion(problem, g).Population.EvaluatedCandidates.Count),
};

foreach (var job in jobs)
{
    var warm = Stopwatch.StartNew();
    while (warm.ElapsedMilliseconds < 700) job.Run(RandomNumberGenerator.Create(77));
    Thread.Sleep(150);
    var times = new List<double>();
    long bytes = 0;
    var watch = Stopwatch.StartNew();
    while (watch.ElapsedMilliseconds < 1000 || times.Count < 5)
    {
        var g = RandomNumberGenerator.Create(77);
        var before = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        job.Run(g);
        times.Add(Stopwatch.GetElapsedTime(start).TotalMicroseconds / job.Calls);
        bytes = GC.GetTotalAllocatedBytes(true) - before;
    }
    times.Sort();
    Console.WriteLine(FormattableString.Invariant(
        $"{args[0]} {job.Name} {times[times.Count / 2]:F4} {times[0]:F4} {(double)bytes / job.Calls:F2}"));
}
GC.KeepAlive(sink);
```

</details>
