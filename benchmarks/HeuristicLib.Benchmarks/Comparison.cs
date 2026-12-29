using System.Collections.Concurrent;
using System.Text.Json;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>Measures a workload in a build, or throws a <see cref="MeasurementException"/>.</summary>
public delegate Measurement Measure(Build build, string workload);

/// <summary>A workload that could not be measured. The other workloads continue.</summary>
public sealed class MeasurementException(string message) : Exception(message);

/// <summary>One process. The second pass repeats the workloads that were not clearly unchanged in the first.</summary>
public sealed record Sample(string Build, string Workload, int Pass, int Round, Measurement Measurement);

public sealed record Result(
    string Workload, double BaseNanoseconds, double CandidateNanoseconds, Ratio Ratio, long BaseBytes, long CandidateBytes,
    bool AllocatesMore, Agreement Agreement, Verdict Verdict, int Pass);

/// <summary>Measures the builds in turn, in rounds, and judges the times.</summary>
/// <param name="builds">The base and the candidate, or the candidate alone for a dry run.</param>
/// <param name="measure">Starts one process.</param>
/// <param name="lines">Receives each sample as one line of JSON.</param>
public sealed class Comparison(IReadOnlyList<Build> builds, Measure measure, TextWriter lines)
{
    private const int FirstRounds = 5;
    private const int SecondRounds = 10;

    private readonly List<Sample> samples = [];
    private readonly ConcurrentDictionary<string, string> failures = [];

    public IReadOnlyList<Sample> Samples => samples;

    /// <summary>The workloads that could not be measured, with the reason. They have no result.</summary>
    public IReadOnlyDictionary<string, string> Failures => failures;

    /// <summary>
    /// Runs every workload once in each build and returns those whose results differ. The times mean nothing, so the
    /// processes may disturb each other.
    /// </summary>
    public string[] Check(IReadOnlyList<string> workloads, CancellationToken stop)
    {
        var degree = Math.Max(1, Environment.ProcessorCount / 2);
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = stop };
        Parallel.ForEach(
            workloads.SelectMany(workload => builds.Select(build => (build, workload))), parallel,
            run => MeasureOnce(run.build, run.workload, pass: 1, round: 1));
        return [.. workloads.Where(workload => AgreementOf(workload) == Agreement.Different)];
    }

    /// <summary>
    /// Measures every workload. Everything but "within the threshold" is measured again from scratch, and that second
    /// measurement decides alone: adding rounds until the answer looks clear would inflate false alarms.
    /// </summary>
    public IReadOnlyList<Result> Run(IReadOnlyList<string> workloads, double threshold)
    {
        MeasureRounds(workloads, pass: 1, FirstRounds);
        var results = Judge(workloads, pass: 1, threshold);
        // Measuring again cannot make different results comparable.
        string[] unclear =
        [
            .. results.Where(result => result.Verdict is not (Verdict.Within or Verdict.DifferentResults)).Select(result => result.Workload)
        ];
        if (unclear.Length == 0)
            return results;
        Console.WriteLine($"Measuring {unclear.Length} of {workloads.Count} workloads again");
        MeasureRounds(unclear, pass: 2, SecondRounds);
        return [.. results.Where(result => !unclear.Contains(result.Workload)), .. Judge(unclear, pass: 2, threshold)];
    }

    private void MeasureRounds(IReadOnlyList<string> workloads, int pass, int rounds)
    {
        for (var round = 1; round <= rounds; round++)
        {
            Console.WriteLine($"Round {round} of {rounds}, {workloads.Count} workloads");
            foreach (var (i, workload) in workloads.Index())
            {
                // Which build goes first alternates per workload and round, so a drift hits both builds alike.
                foreach (var build in (round + i) % 2 == 0 ? builds : builds.Reverse())
                    MeasureOnce(build, workload, pass, round);
            }
        }
    }

    private void MeasureOnce(Build build, string workload, int pass, int round)
    {
        if (failures.ContainsKey(workload))
            return;
        try
        {
            var sample = new Sample(build.Name, workload, pass, round, measure(build, workload));
            lock (samples)
                samples.Add(sample);
            lines.WriteLine(JsonSerializer.Serialize(sample));
        }
        catch (MeasurementException exception)
        {
            failures[workload] = $"{build.Name}: {exception.Message}";
            Console.WriteLine($"{workload} failed in the {build.Name}: {exception.Message}");
        }
    }

    // Uses both passes, because results that vary can do so at any time.
    private Agreement AgreementOf(string workload)
    {
        return ResultDigest.Compare(samples.Where(sample => sample.Workload == workload).Select(sample => sample.Measurement.Results));
    }

    private Result[] Judge(IEnumerable<string> workloads, int pass, double threshold)
    {
        return [.. workloads.Where(workload => !failures.ContainsKey(workload)).Select(workload => Judge(workload, pass, threshold))];
    }

    private Result Judge(string workload, int pass, double threshold)
    {
        var measurements = samples.Where(sample => sample.Workload == workload && sample.Pass == pass)
            .ToLookup(sample => sample.Build, sample => sample.Measurement);
        double[] baseTimes = [.. measurements["base"].Select(measurement => measurement.Nanoseconds)];
        double[] candidateTimes = [.. measurements["candidate"].Select(measurement => measurement.Nanoseconds)];
        long[] baseBytes = [.. measurements["base"].Select(measurement => measurement.Bytes).Order()];
        long[] candidateBytes = [.. measurements["candidate"].Select(measurement => measurement.Bytes).Order()];
        var ratio = Statistics.Compare(baseTimes, candidateTimes);
        var agreement = AgreementOf(workload);
        // Most workloads allocate the same bytes in each process, but a few vary by up to 1%, so a fixed tolerance would hide
        // small increases elsewhere. The margin of eight bytes covers rounding.
        return new Result(
            workload, Statistics.Median(baseTimes), Statistics.Median(candidateTimes), ratio, baseBytes[baseBytes.Length / 2],
            candidateBytes[candidateBytes.Length / 2], candidateBytes[0] >= baseBytes[^1] + 8, agreement,
            agreement == Agreement.Different ? Verdict.DifferentResults : Statistics.Judge(ratio, threshold), pass);
    }
}
