using System.Runtime.InteropServices;
using System.Text;
using BenchmarkDotNet.Environments;

namespace HEAL.HeuristicLib.Benchmarks;

public static class Report
{
    public static string Write(
        Options options, Build baseline, Build candidate, IReadOnlyList<string> notes, Comparison comparison, IReadOnlyList<Result> results)
    {
        var limit = $"{options.Threshold:0.##%}";
        var processor = HostEnvironmentInfo.GetCurrent().Cpu.Value?.ProcessorName;
        var text = new StringBuilder()
            .Append($"`{options.Arguments}`\n\n")
            .Append($"- Base {baseline.Source}, candidate {candidate.Source}\n")
            .Append($"- {processor}, {(FastCores.Mask is null ? "all" : "only the fast")} cores, {RuntimeInformation.OSDescription}\n");
        foreach (var note in notes)
            text.Append($"- {note}\n");
        foreach (var (workload, reason) in comparison.Failures.OrderBy(failure => failure.Key))
            text.Append($"- **{workload} failed** in the {reason.Split('\n')[0].Trim()}\n");

        if (results.Count == 0)
            return text.ToString();
        var counts = results.CountBy(result => result.Verdict).OrderByDescending(count => count.Key)
            .Select(count => $"{count.Value} {Name(count.Key, limit)}");
        text.Append($"\n{string.Join(", ", counts)}. {results.Count(result => result.AllocatesMore)} allocate more.\n\n")
            .Append("| Workload | Base | Candidate | Time ratio (95% interval) | Bytes | Result |\n")
            .Append("| --- | ---: | ---: | --- | --- | --- |\n");
        foreach (var result in results.OrderByDescending(result => result.Verdict).ThenByDescending(result => result.Ratio.Estimate))
        {
            var (estimate, low, high) = result.Ratio;
            text.Append($"| {result.Workload} | {Time(result.BaseNanoseconds)} | {Time(result.CandidateNanoseconds)} ")
                .Append($"| {estimate:F3} ({low:F3} to {high:F3}) | {Bytes(result)} | {Describe(result, limit)} |\n");
        }
        return text.ToString();
    }

    private static string Describe(Result result, string limit)
    {
        var name = Name(result.Verdict, limit);
        // An interval beside 1 gets no word of its own: up to one in twenty unchanged workloads has one.
        var text = result.Verdict == Verdict.Within ? name : $"**{name}**";
        if (result.Agreement == Agreement.Rounding)
            text += ", results differ by rounding";
        return result.Pass > 1 ? text + ", measured again" : text;
    }

    private static string Name(Verdict verdict, string limit)
    {
        return verdict switch
        {
            Verdict.Within => $"within {limit}",
            Verdict.DifferentResults => "different results",
            _ => verdict.ToString().ToLowerInvariant()
        };
    }

    private static string Bytes(Result result)
    {
        if (result.AllocatesMore)
            return $"{result.BaseBytes} to {result.CandidateBytes} **more**";
        return result.BaseBytes == result.CandidateBytes ? $"{result.BaseBytes}" : $"{result.BaseBytes} to {result.CandidateBytes}";
    }

    private static string Time(double nanoseconds)
    {
        return nanoseconds switch
        {
            < 1e3 => $"{nanoseconds:F1} ns",
            < 1e6 => $"{nanoseconds / 1e3:F1} µs",
            _ => $"{nanoseconds / 1e6:F2} ms"
        };
    }
}
