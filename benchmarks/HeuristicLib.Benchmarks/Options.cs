using System.IO.Enumeration;
using CommandLine;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>A mistake in a call, whose message is all the user needs.</summary>
public sealed class UsageException(string message) : Exception(message);

[Verb("compare", HelpText = "Compare performance with a Git revision.")]
public sealed class CompareOptions
{
    [Option("base", Required = true, HelpText = "Git revision to compare with the working tree.")]
    public string Base { get; init; } = null!;

    [Option("rounds", Default = 5, HelpText = "Rounds per revision, from 4 to 20.")]
    public int Rounds { get; init; }

    [Option("threshold", Default = 10.0, HelpText = "Minimum change in percent.")]
    public double ThresholdPercent { get; init; }

    [Option("fast-cores", HelpText = "Require fast-core pinning on a supported Windows hybrid CPU.")]
    public bool UseFastCores { get; init; }

    [Value(0, MetaName = "workloads", HelpText = "Workload patterns such as VectorBenchmarks.*. Omit to run all.")]
    public IEnumerable<string> Patterns { get; init; } = [];

    public double Threshold => ThresholdPercent / 100;

    internal void Validate()
    {
        if (Rounds is < 4 or > 20)
            throw new UsageException("--rounds needs an integer from 4 to 20.");
        if (!double.IsFinite(Threshold) || Threshold <= 0)
            throw new UsageException("--threshold needs a positive percentage, such as 2.5.");
    }

    /// <summary>The names that match a pattern, or all of them without a pattern.</summary>
    public string[] Select(IReadOnlyList<string> names)
    {
        if (Patterns.FirstOrDefault(pattern => !names.Any(name => Matches(name, pattern))) is string unknown)
            throw new UsageException($"No workload is called '{unknown}'. Use --list flat to see the benchmark methods.");
        return [.. names.Where(name => !Patterns.Any() || Patterns.Any(pattern => Matches(name, pattern)))];
    }

    private static bool Matches(string name, string pattern)
    {
        return FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: false);
    }
}

[Verb("catalog", Hidden = true)]
public sealed class CatalogOptions;

[Verb("measure", Hidden = true)]
public sealed class MeasureOptions
{
    [Value(0, Required = true, MetaName = "workload")]
    public string Workload { get; init; } = null!;
}
