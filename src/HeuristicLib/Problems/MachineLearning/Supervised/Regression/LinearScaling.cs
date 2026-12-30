using System.Numerics;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.MachineLearning;

public readonly record struct LinearScalingParameters(double Slope, double Intercept);

public static class LinearScaling
{
    public static LinearScalingParameters Fit(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        if (predictedValues.Length != targetValues.Length)
            throw new ArgumentException("The predicted and target value spans must have the same length.");
        if (predictedValues.IsEmpty)
            throw new ArgumentException("Linear scaling requires at least one predicted and target value.");

        return FitWithTargetMean(predictedValues, targetValues, DescriptiveStatistics.Mean(targetValues));
    }

    internal static LinearScalingParameters FitWithTargetMean(
        ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues, double meanY)
    {
        var meanX = DescriptiveStatistics.Mean(predictedValues);
        var meanXVector = new Vector<double>(meanX);
        var meanYVector = new Vector<double>(meanY);
        var sumSqXVector = Vector<double>.Zero;
        var crossVector = Vector<double>.Zero;
        var index = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(predictedValues.Length);

        for (; index < vectorizedCount; index += Vector<double>.Count)
        {
            var deviationX = new Vector<double>(predictedValues.Slice(index)) - meanXVector;
            var deviationY = new Vector<double>(targetValues.Slice(index)) - meanYVector;
            sumSqXVector += deviationX * deviationX;
            crossVector += deviationX * deviationY;
        }

        var sumSqX = Vector.Sum(sumSqXVector);
        var crossDeviationSum = Vector.Sum(crossVector);
        for (; index < predictedValues.Length; index++)
        {
            var deviationX = predictedValues[index] - meanX;
            var deviationY = targetValues[index] - meanY;
            sumSqX += deviationX * deviationX;
            crossDeviationSum += deviationX * deviationY;
        }

        if (!double.IsFinite(crossDeviationSum))
        {
            crossDeviationSum = DescriptiveStatistics.CrossDeviationSumAfterOverflow(
                predictedValues, targetValues, meanX, meanY, crossDeviationSum);
        }

        var count = predictedValues.Length;
        var predictionVariance = sumSqX / count;
        if (predictionVariance <= 0.0 || double.IsNaN(predictionVariance))
            return new LinearScalingParameters(0.0, meanY);

        var slope = (crossDeviationSum / count) / predictionVariance;
        var intercept = meanY - (slope * meanX);
        return new LinearScalingParameters(slope, intercept);
    }

    public static void Apply(ReadOnlySpan<double> values, LinearScalingParameters parameters, Span<double> destination)
    {
        if (values.Length != destination.Length)
            throw new ArgumentException("The source and destination spans must have the same length.", nameof(destination));

        if (values.Overlaps(destination, out var elementOffset) && elementOffset != 0)
        {
            throw new ArgumentException(
                "The source and destination spans may only overlap when they begin at the same location.",
                nameof(destination));
        }

        var slope = parameters.Slope;
        var intercept = parameters.Intercept;
        var slopeVec = new Vector<double>(slope);
        var interceptVec = new Vector<double>(intercept);
        var index = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(values.Length);
        for (; index < vectorizedCount; index += Vector<double>.Count)
            ((new Vector<double>(values.Slice(index)) * slopeVec) + interceptVec).CopyTo(destination.Slice(index));

        for (; index < values.Length; index++)
            destination[index] = (values[index] * slope) + intercept;
    }
}
