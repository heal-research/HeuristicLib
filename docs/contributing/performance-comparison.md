# Compare performance

Use BenchmarkDotNet to investigate one version. Use `compare` to measure a change against a Git revision on the same machine. Run the commands from the repository root.

## Run benchmarks

```console
dotnet run --project benchmarks/HeuristicLib.Benchmarks -c Release -- --list flat
dotnet run --project benchmarks/HeuristicLib.Benchmarks -c Release -- --job dry --inProcess --filter "*"
dotnet run --project benchmarks/HeuristicLib.Benchmarks -c Release -- --filter "*VectorBenchmarks.Add" --memory --exporters json
```

The dry job checks that the workloads run. CI uses it without judging performance. For the standard [BenchmarkDotNet options](https://benchmarkdotnet.org/articles/guides/console-args.html), use `--help`. These commands use BenchmarkDotNet's own settings, including `--affinity` for manual core selection.

## Compare a change

Use `compare --help` for comparison options and their defaults.

```console
dotnet run --project benchmarks/HeuristicLib.Benchmarks -c Release -- compare --base origin/main "SelectionBenchmarks.*"
dotnet run --project benchmarks/HeuristicLib.Benchmarks -c Release -- compare --base HEAD --rounds 10 --threshold 5 VectorBenchmarks.Add
```

The candidate is your working tree, including uncommitted changes. The base can be a branch, commit or tag. Omit the workload names to run all workloads. Patterns match the whole `Class.Method` name including any parameters. Use `*` to match any text.

Both builds use the working tree's benchmark project. Leave the files alone during the builds. If any benchmark cannot compile against the base, the comparison stops, even if you selected another method in that file. Use workloads that compile against both revisions.

**Check correctness separately.** The runner compares times and allocations. It cannot tell whether a change skipped work, altered random draws or returned a different answer. Use tests to establish equivalent behavior before interpreting a speedup.

## Reproduce a measurement

Leave the machine idle. On a Windows hybrid processor with a single processor group, the comparison pins both versions to the available fast cores. Add `--fast-cores` to require this. Otherwise, when detection is unavailable, workers inherit the existing affinity. Keep the same core selection when repeating a run, especially for parallel workloads.

Each round runs both builds in fresh processes, alternating which goes first. Each process runs 60 warm-up iterations to give .NET time to optimize hot methods, then reports the overhead-adjusted median of five measured iterations. BenchmarkDotNet targets 100 ms per iteration, so warm-up alone can take about a minute per workload across the default five rounds.

Choose 4 to 20 rounds with `--rounds`. For a decision, repeat the selected workload with ten rounds. There is no automatic second pass. When you compare many workloads, the chance of at least one false alarm increases.

## Read the report

Look in `artifacts/benchmarks/<time>` for `report.md` and the process samples in `measurements.jsonl`. Include the report in the pull request when it supports a decision. Compare values only within one run.

The table shows median nanoseconds and allocated bytes per operation. A question mark means allocation data was unavailable. The time ratio estimates candidate time divided by base time from all pairs of process medians. The 95% interval comes from the Mann–Whitney test on log ratios.

At the default 10% threshold, **Slower** requires an estimate of at least 1.1 and an interval entirely above 1. **Faster** requires an estimate of at most 1/1.1 and an interval entirely below 1. **Within** means the interval lies inside those thresholds. Other results are **Inconclusive**. Use `--threshold` to set the percentage.

The comparison exits with 1 for a slowdown, 2 for invalid input or a failed measurement and 0 otherwise. Allocation changes never decide the exit code.

## Add a workload

Add a `[Benchmark]` method under `benchmarks/HeuristicLib.Benchmarks/Workloads`. Prepare inputs in `[GlobalSetup]`, use fixed seeds and return the computed result. Keep each invocation independent. Run the dry job and the relevant correctness tests.
