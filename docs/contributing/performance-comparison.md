# Compare performance

Find out whether a change makes HeuristicLib slower or faster. The benchmark program builds your working tree and an earlier revision, measures both in turn on your computer and reports the difference.

## Compare your change

Run the commands from the root of the repository. The base is a commit, a branch or a tag. The candidate is always your working tree, with uncommitted changes.

```console
dotnet run --project benchmarks/HeuristicLib.Benchmarks --configuration Release -- list
dotnet run --project benchmarks/HeuristicLib.Benchmarks --configuration Release -- dry --base origin/main
dotnet run --project benchmarks/HeuristicLib.Benchmarks --configuration Release -- compare --base origin/main "SelectionBenchmarks.*"
dotnet run --project benchmarks/HeuristicLib.Benchmarks --configuration Release -- compare --base origin/main
```

1. `list` prints the names of the workloads.
2. `dry` runs every workload once in both versions. It takes less than a minute and tells whether they run and compute the same results. It says nothing about speed. Without `--base` it runs only your working tree, as CI does.
3. `compare` with names measures only those workloads. `*` stands for any text. One workload takes one to two minutes.
4. `compare` without names measures all workloads, which takes 20 to 30 minutes.

**Leave the computer alone while it measures.** Builds and other programs make the results uncertain. On a processor with fast and slow cores, Windows moves a program like this one to the slow ones after a few seconds, which looks like a slowdown of about 20%. The program therefore uses only the fast cores on Windows. On other systems it does not choose cores.

## Read the report

The report appears in the console and in `artifacts/benchmarks/<time>/report.md`, next to `measurements.jsonl` with the result of each process. Git ignores the folder. Put the report in the pull request when it supports a decision.

| Result            | Meaning at the default threshold of 10%                                                                   |
| ----------------- | --------------------------------------------------------------------------------------------------------- |
| slower            | A change is shown, and the best estimate of the time ratio is at least 1.1                                |
| faster            | A change is shown, and the best estimate is at most 1/1.1, about 9% less time                             |
| within 10%        | The whole interval lies between 1/1.1 and 1.1                                                             |
| inconclusive      | The change may lie on either side of the threshold. It is close to 10%, or the measurements vary too much |
| different results | The processes did not all compute the same, so the program does not judge the times                       |

- **Every process gives one value.** The first measurement starts five processes for each version. Workloads that are slower, faster or inconclusive are measured again with ten, and only that second measurement counts. `measured again` marks those rows.
- **The time ratio** is the candidate's time divided by the base's time. The interval after it holds the true ratio in about 95% of the comparisons.
- **A small change can hide in `within 10%`.** An interval that lies completely above or below 1 hints at one, but up to one in twenty unchanged workloads has such an interval too. Compare again with a lower threshold to find out.
- **More memory is reported and never fails.** `more` after the bytes means that every process of the candidate allocated at least 8 bytes per operation more than every process of the base.
- **The exit code** is 1 when a workload is slower. It is 2 when a workload fails, the results differ or an option is wrong. Otherwise it is 0, also for inconclusive results.

Compare times only within one report. The program makes the runtime optimize code earlier than usual, so an absolute time can differ by about 10% from that in a normal program.

## Know what it can find

A slowdown of exactly the threshold is found only about half of the time. Choose a threshold below the change you look for.

| True slowdown | Found with the default of 10% | Found with `--threshold 5` |
| ------------- | ----------------------------: | -------------------------: |
| 0%            |                         0.04% |                       0.3% |
| 5%            |                            1% |                        52% |
| 10%           |                           50% |                        93% |
| 15%           |                           98% |                        99% |

These rates are averages over all workloads, estimated from repeated measurements on one desktop computer. A slowdown that is not found rarely hides as `within 10%`. Most often the result is inconclusive.

A threshold of 5% suits a change made for speed, with a few chosen workloads. It leaves about 40% of the unchanged workloads inconclusive.

Repeat an inconclusive comparison with only that workload and no other program running. Repeating until the answer pleases makes false alarms likely.

## When the results differ

Code that skips half of its work looks twice as fast. The program therefore compares what each workload returns, such as the final population of a run, and judges the times only if both versions return the same.

- **You did not mean to change results:** the change has a defect, or it draws random numbers in another order.
- **You did:** the versions do different work, and their times do not tell which is faster. Compare the workloads that the change leaves alone.
- **Processes of the same version differ** in `measurements.jsonl`: the code depends on something that changes with every process, such as the hash code of a string.
- **The report says `results differ by rounding`:** the results agree to nine significant digits, as after summing in another order. The times are judged as usual.

The comparison sees only what a workload returns. A version that reaches the same result with fewer steps counts as faster.

## Compare across an API change

The base runs your version of the workloads, so an edited workload cannot look like a slower library. When a workload file does not compile against the base, the base uses its own version of that file. If it has none, those workloads are left out. The report names the files.

A base from before this program has no version of the shared files `Results.cs` and `Fixtures.cs`. If the library's API was too different then, the comparison ends with `The base ... does not build`.

## Add a workload

Add a method with `[Benchmark]` to a class in `benchmarks/HeuristicLib.Benchmarks/Workloads`.

- **Return everything the operation computes**, not a count or a sum. Work that does not affect the returned value can disappear unnoticed.
- **Do the same work in every call.** Create random number generators inside the method and do not change the inputs. The program rejects a workload whose later calls return something else.
- **Prepare the inputs in the setup**, with fixed seeds.
- **Add a rule to `Results.cs`** when the result has a new type. The program refuses types without a rule, and collections that could compute their items later.

Then run `dry` with the name of the workload.
