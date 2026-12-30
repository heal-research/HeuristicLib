using System.Numerics;

namespace HEAL.HeuristicLib.Numerics;

public static class DescriptiveStatistics
{
    public static double Mean(ReadOnlySpan<double> values)
    {
        if (values.IsEmpty)
            return double.NaN;
        if (values.Length == 1)
            return values[0];

        var origin = values[0];
        var originVector = new Vector<double>(origin);
        var sum = Vector<double>.Zero;
        var index = 0;

        for (; index <= values.Length - Vector<double>.Count; index += Vector<double>.Count)
            sum += new Vector<double>(values[index..]) - originVector;

        var deviationSum = Vector.Sum(sum);
        for (; index < values.Length; index++)
            deviationSum += values[index] - origin;

        var mean = origin + deviationSum / values.Length;
        return double.IsFinite(mean) ? mean : MeanAfterOverflow(values);
    }

    /// <summary>Recomputes a nonfinite mean, whose deviations or sum overflowed or met a nonfinite value.</summary>
    /// <remarks>
    /// Each value is scaled by the same power of two, so the scaled sum cannot overflow. The scaling is exact except for
    /// values close to the subnormal range. Clamping keeps rounding within the range of the values. Nonfinite values
    /// decide the mean alone and in any order: their sum is an infinity, or NaN for a NaN or infinities of both signs.
    /// </remarks>
    internal static double MeanAfterOverflow(ReadOnlySpan<double> values)
    {
        var exponent = BitOperations.Log2((uint)values.Length) + 2;
        var scaledSum = 0.0;
        var nonfiniteSum = 0.0;
        double minimum = double.PositiveInfinity, maximum = double.NegativeInfinity;
        foreach (var value in values)
        {
            if (!double.IsFinite(value))
            {
                nonfiniteSum += value;
                continue;
            }

            scaledSum += Math.ScaleB(value, -exponent);
            minimum = Math.Min(minimum, value);
            maximum = Math.Max(maximum, value);
        }

        // Only a nonfinite value makes this sum differ from zero, and NaN differs as well.
        return nonfiniteSum != 0.0
            ? nonfiniteSum
            : Math.Clamp(Math.ScaleB(scaledSum / values.Length, exponent), minimum, maximum);
    }

    /// <summary>Combines a mean with another mean that represents <paramref name="otherCount"/> of <paramref name="combinedCount"/> observations.</summary>
    /// <remarks>
    /// Finite means can have a weighted difference beyond the double range. Their weighted average cannot leave their
    /// range, so it is interpolated instead. Nonfinite means add up, so the order of merging does not matter.
    /// </remarks>
    internal static double MergeMean(double mean, double otherMean, long otherCount, long combinedCount)
    {
        var weightedDelta = (otherMean - mean) * otherCount;
        if (double.IsFinite(weightedDelta))
            return mean + weightedDelta / combinedCount;
        if (!double.IsFinite(mean) || !double.IsFinite(otherMean))
            return mean + otherMean;

        var interpolated = double.Lerp(mean, otherMean, (double)otherCount / combinedCount);
        return Math.Clamp(interpolated, Math.Min(mean, otherMean), Math.Max(mean, otherMean));
    }

    // Keep the usual rounding unless the square or the count-weighted numerator overflows.
    internal static double MergeVarianceTerm(double delta, double firstCount, double secondCount, double combinedCount)
    {
        var term = delta * delta * firstCount * secondCount / combinedCount;
        if (!double.IsInfinity(term))
            return term;

        var weight = firstCount * secondCount / combinedCount;
        return delta * (delta * weight);
    }

    /// <summary>Multiplies the deviations of two values from their means by a weight.</summary>
    /// <remarks>
    /// A deviation of finite values can exceed the double range while the weighted product does not, or meets a zero
    /// deviation. Such a deviation is halved and the product rescaled. Nonfinite operands keep the ordinary product.
    /// </remarks>
    internal static double WeightedDeviationProduct(double x, double meanX, double y, double meanY, double weight)
    {
        var deviationX = x - meanX;
        var deviationY = y - meanY;
        var product = deviationX * deviationY * weight;
        if (double.IsFinite(product) || !double.IsFinite(x) || !double.IsFinite(meanX) || !double.IsFinite(y) || !double.IsFinite(meanY) ||
            !double.IsFinite(weight))
        {
            return product;
        }

        // A merge weight below one can bring an overflowing product of finite deviations back into range.
        if (weight < 1.0 && double.IsFinite(deviationX) && double.IsFinite(deviationY))
            return deviationX * (deviationY * weight);

        var exponent = 0;
        if (double.IsInfinity(deviationX))
        {
            deviationX = x * 0.5 - meanX * 0.5;
            exponent++;
        }

        if (double.IsInfinity(deviationY))
        {
            deviationY = y * 0.5 - meanY * 0.5;
            exponent++;
        }

        return Math.ScaleB(deviationX * deviationY * weight, exponent);
    }

    internal static double Correlation(long count, double secondCentralMomentSumX, double secondCentralMomentSumY, double crossDeviationSum)
    {
        if (count <= 1 || !double.IsFinite(secondCentralMomentSumX) || !double.IsFinite(secondCentralMomentSumY) ||
            secondCentralMomentSumX <= 0.0 || secondCentralMomentSumY <= 0.0)
        {
            return double.NaN;
        }

        // The product of both sums can overflow, or lose precision below the normal range, while each sum is representable.
        var product = secondCentralMomentSumX * secondCentralMomentSumY;
        var correlation = double.IsNormal(product)
            ? crossDeviationSum / Math.Sqrt(product)
            : crossDeviationSum / Math.Sqrt(secondCentralMomentSumX) / Math.Sqrt(secondCentralMomentSumY);
        return Math.Clamp(correlation, -1.0, 1.0);
    }

    public static MeanVarianceStatistics MeanVariance(ReadOnlySpan<double> values) => new(AccumulateMeanVariance(values));

    public static MomentStatistics Moments(ReadOnlySpan<double> values) => new(AccumulateMoments(values));

    public static CovarianceStatistics Covariance(ReadOnlySpan<double> xValues, ReadOnlySpan<double> yValues) => new(AccumulateCovariance(xValues, yValues));

    internal static MeanVarianceAccumulator AccumulateMeanVariance(ReadOnlySpan<double> values)
    {
        if (values.IsEmpty)
            return default;

        var mean = Mean(values);
        var meanVector = new Vector<double>(mean);
        var secondCentralMomentSumVector = Vector<double>.Zero;
        var index = 0;

        for (; index <= values.Length - Vector<double>.Count; index += Vector<double>.Count)
        {
            var deviation = new Vector<double>(values[index..]) - meanVector;
            secondCentralMomentSumVector += deviation * deviation;
        }

        var secondCentralMomentSum = Vector.Sum(secondCentralMomentSumVector);
        for (; index < values.Length; index++)
        {
            var deviation = values[index] - mean;
            secondCentralMomentSum += deviation * deviation;
        }

        return new MeanVarianceAccumulator(values.Length, mean, secondCentralMomentSum);
    }

    internal static MomentAccumulator AccumulateMoments(ReadOnlySpan<double> values)
    {
        if (values.IsEmpty)
            return default;

        var mean = Mean(values);
        var meanVector = new Vector<double>(mean);
        var secondCentralMomentSumVector = Vector<double>.Zero;
        var thirdCentralMomentSumVector = Vector<double>.Zero;
        var fourthCentralMomentSumVector = Vector<double>.Zero;
        var index = 0;

        for (; index <= values.Length - Vector<double>.Count; index += Vector<double>.Count)
        {
            var deviation = new Vector<double>(values[index..]) - meanVector;
            var deviationSquared = deviation * deviation;
            secondCentralMomentSumVector += deviationSquared;
            thirdCentralMomentSumVector += deviationSquared * deviation;
            fourthCentralMomentSumVector += deviationSquared * deviationSquared;
        }

        var secondCentralMomentSum = Vector.Sum(secondCentralMomentSumVector);
        var thirdCentralMomentSum = Vector.Sum(thirdCentralMomentSumVector);
        var fourthCentralMomentSum = Vector.Sum(fourthCentralMomentSumVector);

        for (; index < values.Length; index++)
        {
            var deviation = values[index] - mean;
            var deviationSquared = deviation * deviation;
            secondCentralMomentSum += deviationSquared;
            thirdCentralMomentSum += deviationSquared * deviation;
            fourthCentralMomentSum += deviationSquared * deviationSquared;
        }

        return new MomentAccumulator(values.Length, mean, secondCentralMomentSum, thirdCentralMomentSum, fourthCentralMomentSum);
    }

    internal static CovarianceAccumulator AccumulateCovariance(ReadOnlySpan<double> xValues, ReadOnlySpan<double> yValues)
    {
        if (xValues.Length != yValues.Length)
            throw new ArgumentException("The paired value spans must have the same length.");
        if (xValues.IsEmpty)
            return default;

        var meanX = Mean(xValues);
        var meanY = Mean(yValues);
        var meanXVector = new Vector<double>(meanX);
        var meanYVector = new Vector<double>(meanY);
        var secondCentralMomentSumXVector = Vector<double>.Zero;
        var secondCentralMomentSumYVector = Vector<double>.Zero;
        var crossDeviationSumVector = Vector<double>.Zero;
        var index = 0;

        for (; index <= xValues.Length - Vector<double>.Count; index += Vector<double>.Count)
        {
            var deviationX = new Vector<double>(xValues[index..]) - meanXVector;
            var deviationY = new Vector<double>(yValues[index..]) - meanYVector;
            secondCentralMomentSumXVector += deviationX * deviationX;
            secondCentralMomentSumYVector += deviationY * deviationY;
            crossDeviationSumVector += deviationX * deviationY;
        }

        var secondCentralMomentSumX = Vector.Sum(secondCentralMomentSumXVector);
        var secondCentralMomentSumY = Vector.Sum(secondCentralMomentSumYVector);
        var crossDeviationSum = Vector.Sum(crossDeviationSumVector);

        for (; index < xValues.Length; index++)
        {
            var deviationX = xValues[index] - meanX;
            var deviationY = yValues[index] - meanY;
            secondCentralMomentSumX += deviationX * deviationX;
            secondCentralMomentSumY += deviationY * deviationY;
            crossDeviationSum += deviationX * deviationY;
        }

        if (!double.IsFinite(crossDeviationSum))
        {
            crossDeviationSum = CrossDeviationSumAfterOverflow(xValues, yValues, meanX, meanY, crossDeviationSum);
        }

        return new CovarianceAccumulator(xValues.Length, meanX, meanY, secondCentralMomentSumX, secondCentralMomentSumY, crossDeviationSum);
    }

    /// <summary>Recomputes a nonfinite cross-deviation sum of finite pairs whose deviations overflowed.</summary>
    /// <remarks>A nonfinite value keeps <paramref name="crossDeviationSum"/>.</remarks>
    internal static double CrossDeviationSumAfterOverflow(
        ReadOnlySpan<double> xValues, ReadOnlySpan<double> yValues, double meanX, double meanY, double crossDeviationSum)
    {
        var sum = 0.0;
        for (var index = 0; index < xValues.Length; index++)
        {
            if (!double.IsFinite(xValues[index]) || !double.IsFinite(yValues[index]))
            {
                return crossDeviationSum;
            }

            sum += WeightedDeviationProduct(xValues[index], meanX, yValues[index], meanY, 1.0);
        }

        return sum;
    }
}

public readonly record struct MeanVarianceStatistics
{
    private readonly MeanVarianceAccumulator accumulator;

    internal MeanVarianceStatistics(MeanVarianceAccumulator accumulator)
    {
        this.accumulator = accumulator;
    }

    public long Count => accumulator.Count;
    public double Mean => Count > 0 ? accumulator.Mean : double.NaN;
    public double PopulationVariance => Count > 0 ? accumulator.SecondCentralMomentSum / Count : double.NaN;
    public double SampleVariance => Count > 1 ? accumulator.SecondCentralMomentSum / (Count - 1) : double.NaN;
    public double PopulationStandardDeviation => Math.Sqrt(PopulationVariance);
    public double SampleStandardDeviation => Math.Sqrt(SampleVariance);
}

public readonly record struct MomentStatistics
{
    private readonly MomentAccumulator accumulator;

    internal MomentStatistics(MomentAccumulator accumulator)
    {
        this.accumulator = accumulator;
    }

    public long Count => accumulator.Count;
    public double Mean => Count > 0 ? accumulator.Mean : double.NaN;
    public double PopulationVariance => Count > 0 ? accumulator.SecondCentralMomentSum / Count : double.NaN;
    public double SampleVariance => Count > 1 ? accumulator.SecondCentralMomentSum / (Count - 1) : double.NaN;
    public double PopulationStandardDeviation => Math.Sqrt(PopulationVariance);
    public double SampleStandardDeviation => Math.Sqrt(SampleVariance);

    public double PopulationSkewness => Count > 0 && accumulator.SecondCentralMomentSum > 0.0
        ? Math.Sqrt(Count) * accumulator.ThirdCentralMomentSum / Math.Pow(accumulator.SecondCentralMomentSum, 1.5)
        : double.NaN;

    public double SampleSkewness => Count > 2
        ? Math.Sqrt(Count * (Count - 1.0)) / (Count - 2.0) * PopulationSkewness
        : double.NaN;

    public double PopulationExcessKurtosis => Count > 0 && accumulator.SecondCentralMomentSum > 0.0
        ? Count * accumulator.FourthCentralMomentSum / (accumulator.SecondCentralMomentSum * accumulator.SecondCentralMomentSum) - 3.0
        : double.NaN;

    public double SampleExcessKurtosis => Count > 3
        ? (Count - 1.0) / ((Count - 2.0) * (Count - 3.0)) * ((Count + 1.0) * PopulationExcessKurtosis + 6.0)
        : double.NaN;
}

public readonly record struct CovarianceStatistics
{
    private readonly CovarianceAccumulator accumulator;

    internal CovarianceStatistics(CovarianceAccumulator accumulator)
    {
        this.accumulator = accumulator;
    }

    public long Count => accumulator.Count;
    public double MeanX => Count > 0 ? accumulator.MeanX : double.NaN;
    public double MeanY => Count > 0 ? accumulator.MeanY : double.NaN;
    public double PopulationVarianceX => Count > 0 ? accumulator.SecondCentralMomentSumX / Count : double.NaN;
    public double PopulationVarianceY => Count > 0 ? accumulator.SecondCentralMomentSumY / Count : double.NaN;
    public double SampleVarianceX => Count > 1 ? accumulator.SecondCentralMomentSumX / (Count - 1) : double.NaN;
    public double SampleVarianceY => Count > 1 ? accumulator.SecondCentralMomentSumY / (Count - 1) : double.NaN;
    public double PopulationCovariance => Count > 0 ? accumulator.CrossDeviationSum / Count : double.NaN;
    public double SampleCovariance => Count > 1 ? accumulator.CrossDeviationSum / (Count - 1) : double.NaN;

    /// <summary>Pearson correlation, or NaN if either sum of squared deviations is zero or nonfinite.</summary>
    public double Correlation => DescriptiveStatistics.Correlation(Count, accumulator.SecondCentralMomentSumX, accumulator.SecondCentralMomentSumY, accumulator.CrossDeviationSum);
}

internal readonly record struct MeanVarianceAccumulator(
    long Count,
    double Mean,
    double SecondCentralMomentSum);

internal readonly record struct MomentAccumulator(
    long Count,
    double Mean,
    double SecondCentralMomentSum,
    double ThirdCentralMomentSum,
    double FourthCentralMomentSum);

internal readonly record struct CovarianceAccumulator(
    long Count,
    double MeanX,
    double MeanY,
    double SecondCentralMomentSumX,
    double SecondCentralMomentSumY,
    double CrossDeviationSum);
