using System.Numerics;
using System.Numerics.Tensors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.MachineLearning;

public sealed class MeanAbsoluteErrorMetric : IRegressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var sumVec = Vector<double>.Zero;
        var index = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(predictedValues.Length);
        for (; index < vectorizedCount; index += Vector<double>.Count)
        {
            var diff = new Vector<double>(predictedValues.Slice(index)) - new Vector<double>(targetValues.Slice(index));
            sumVec += Vector.Abs(diff);
        }

        var sum = Vector.Sum(sumVec);
        for (; index < predictedValues.Length; index++)
            sum += Math.Abs(predictedValues[index] - targetValues[index]);

        return sum / predictedValues.Length;
    }
}

public sealed class MaximumAbsoluteErrorMetric : IRegressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var maxVec = Vector<double>.Zero;
        var validMask = Vector<long>.AllBitsSet;
        var index = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(predictedValues.Length);
        for (; index < vectorizedCount; index += Vector<double>.Count)
        {
            var absDiff = Vector.Abs(new Vector<double>(predictedValues.Slice(index)) - new Vector<double>(targetValues.Slice(index)));
            validMask = Vector.BitwiseAnd(validMask, Vector.Equals(absDiff, absDiff));
            maxVec = Vector.Max(maxVec, absDiff);
        }

        if (validMask != Vector<long>.AllBitsSet)
            return double.NaN;

        var max = 0.0;
        for (var lane = 0; lane < Vector<double>.Count; lane++)
        {
            var laneValue = maxVec[lane];
            if (laneValue > max)
                max = laneValue;
        }

        for (; index < predictedValues.Length; index++)
        {
            var diff = Math.Abs(predictedValues[index] - targetValues[index]);
            if (double.IsNaN(diff))
                return double.NaN;
            if (diff > max)
                max = diff;
        }

        return max;
    }
}

public sealed class MeanLogErrorMetric : IRegressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var chunkLength = Math.Min(StackAllocation.MaximumBytes / sizeof(double), predictedValues.Length);
        Span<double> errors = stackalloc double[chunkLength];
        var sum = 0.0;
        for (var offset = 0; offset < predictedValues.Length; offset += chunkLength)
        {
            var count = Math.Min(chunkLength, predictedValues.Length - offset);
            var slice = errors.Slice(0, count);
            TensorPrimitives.Subtract(predictedValues.Slice(offset, count), targetValues.Slice(offset, count), slice);
            TensorPrimitives.Abs(slice, slice);
            TensorPrimitives.LogP1(slice, slice);
            sum += TensorPrimitives.Sum(slice);
        }

        return sum / predictedValues.Length;
    }
}

public sealed class MeanRelativeErrorMetric : IRegressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var one = Vector<double>.One;
        var sumVec = Vector<double>.Zero;
        var index = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(predictedValues.Length);
        for (; index < vectorizedCount; index += Vector<double>.Count)
        {
            var predicted = new Vector<double>(predictedValues.Slice(index));
            var target = new Vector<double>(targetValues.Slice(index));
            sumVec += Vector.Abs(predicted - target) / (Vector.Abs(target) + one);
        }

        var sum = Vector.Sum(sumVec);
        for (; index < predictedValues.Length; index++)
        {
            var target = targetValues[index];
            sum += Math.Abs(predictedValues[index] - target) / (Math.Abs(target) + 1.0);
        }

        return sum / predictedValues.Length;
    }
}
