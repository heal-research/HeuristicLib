namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>Ordered by the attention a result needs, which is the order of the report.</summary>
public enum Verdict
{
    /// <summary>The interval excludes a change over the threshold. A smaller change can still be real.</summary>
    Within,
    Faster,
    Inconclusive,
    Slower,

    /// <summary>The processes did not all compute the same, so the times say nothing about speed.</summary>
    DifferentResults
}

/// <summary>The candidate's time divided by the base's time, with a 95% confidence interval.</summary>
public sealed record Ratio(double Estimate, double Low, double High);

/// <summary>
/// Compares two independent samples that hold one value per process, never one per iteration: iterations of one process
/// share its memory layout and compiled code, so they are not independent.
/// </summary>
/// <remarks>
/// The interval inverts the exact Mann-Whitney test (Hodges and Lehmann, 1963), on logarithms because a slowdown is a
/// factor. Its lower end lies above 1 exactly when the one-sided test rejects at 2.5%.
/// </remarks>
public static class Statistics
{
    public static Ratio Compare(IReadOnlyList<double> baseline, IReadOnlyList<double> candidate)
    {
        double[] differences = [.. candidate.SelectMany(c => baseline.Select(b => Math.Log(c / b))).Order()];
        var excluded = ExcludedPairs(baseline.Count, candidate.Count, tail: 0.025);
        return new Ratio(Math.Exp(Median(differences)), Math.Exp(differences[excluded]), Math.Exp(differences[^(excluded + 1)]));
    }

    public static Verdict Judge(Ratio ratio, double threshold)
    {
        if (ratio.Low > 1 && ratio.Estimate >= 1 + threshold)
            return Verdict.Slower;
        if (ratio.High < 1 && ratio.Estimate <= 1 / (1 + threshold))
            return Verdict.Faster;
        return ratio.High < 1 + threshold && ratio.Low > 1 / (1 + threshold) ? Verdict.Within : Verdict.Inconclusive;
    }

    public static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
    }

    /// <summary>
    /// The largest U with P(statistic &lt;= U) &lt;= tail, or -1 when the samples are too small for that confidence, which is
    /// the case below four values each.
    /// </summary>
    public static int ExcludedPairs(int n, int m, double tail)
    {
        // counts[u] is the number of arrangements of n and m values with Mann-Whitney statistic u.
        var counts = new double[(n * m) + 1];
        counts[0] = 1;
        for (var i = 1; i <= n; i++)
        {
            for (var u = n * m; u >= m + i; u--)
                counts[u] -= counts[u - m - i];
            for (var u = i; u <= n * m; u++)
                counts[u] += counts[u - i];
        }
        var total = counts.Sum();
        var cumulative = 0.0;
        for (var u = 0; u < counts.Length; u++)
        {
            cumulative += counts[u] / total;
            if (cumulative > tail)
                return u - 1;
        }
        return counts.Length - 1;
    }
}
