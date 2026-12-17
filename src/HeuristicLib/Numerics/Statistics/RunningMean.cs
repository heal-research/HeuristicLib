namespace HEAL.HeuristicLib.Numerics;

/// <summary>Accumulates the arithmetic mean without retaining observations.</summary>
/// <remarks>Instances are mutable and not thread-safe. Independent accumulators can be merged.</remarks>
public sealed class RunningMean
{
    private long count;
    private double mean;

    public long Count => count;
    public double Mean => count > 0 ? mean : double.NaN;

    public void Add(double value)
    {
        count++;
        var delta = value - mean;
        mean = double.IsInfinity(delta) && double.IsFinite(value) && double.IsFinite(mean)
            ? Interpolate(mean, value, 1.0 / count)
            : mean + delta / count;
    }

    public void AddRange(ReadOnlySpan<double> values)
    {
        if (values.IsEmpty)
            return;

        Merge(values.Length, DescriptiveStatistics.Mean(values));
    }

    public void Merge(RunningMean other)
    {
        Merge(other.count, other.mean);
    }

    private void Merge(long otherCount, double otherMean)
    {
        if (otherCount <= 0)
            return;

        if (count == 0)
        {
            count = otherCount;
            mean = otherMean;
            return;
        }

        var combinedCount = count + otherCount;
        var weightedDelta = (otherMean - mean) * otherCount;
        mean = double.IsInfinity(weightedDelta) && double.IsFinite(otherMean) && double.IsFinite(mean)
            ? Interpolate(mean, otherMean, (double)otherCount / combinedCount)
            : mean + weightedDelta / combinedCount;
        count = combinedCount;
    }

    public void Reset()
    {
        count = 0;
        mean = 0.0;
    }

    // Finite means can have a difference beyond the double range. Their weighted average cannot leave their range.
    private static double Interpolate(double mean, double otherMean, double otherWeight) =>
        Math.Clamp(double.Lerp(mean, otherMean, otherWeight), Math.Min(mean, otherMean), Math.Max(mean, otherMean));
}
