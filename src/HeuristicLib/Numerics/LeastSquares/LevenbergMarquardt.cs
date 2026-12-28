using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Numerics.Tensors;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.Numerics.LeastSquares;

internal static class LevenbergMarquardt
{
    internal static bool TryMinimize(
        AD.Execution model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets,
        int maximumIterations, [NotNullWhen(true)] out LevenbergMarquardtResult? result,
        CancellationToken cancellationToken = default)
    {
        return TryMinimize(model, initialParameters, targets, maximumIterations, out result, out _, cancellationToken);
    }

    internal static bool TryMinimize(
        AD.Execution model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets,
        int maximumIterations, [NotNullWhen(true)] out LevenbergMarquardtResult? result,
        [NotNullWhen(false)] out LevenbergMarquardtFailure? failure, CancellationToken cancellationToken = default)
    {
        ValidateArguments(model, initialParameters, targets, maximumIterations);
        cancellationToken.ThrowIfCancellationRequested();

        var rowCount = model.RowCount;
        var parameterCount = model.ParameterCount;
        var jacobianLength = checked(rowCount * parameterCount);
        var matrixLength = checked(parameterCount * parameterCount);
        var workLength = checked((matrixLength * 2) + (parameterCount * 4));

        var rentedOutputs = ArrayPool<double>.Shared.Rent(rowCount);
        var rentedResiduals = maximumIterations == 0 ? null : ArrayPool<double>.Shared.Rent(rowCount);
        var rentedJacobian = maximumIterations == 0 ? null : ArrayPool<double>.Shared.Rent(jacobianLength);
        var rentedWork = maximumIterations == 0 ? null : ArrayPool<double>.Shared.Rent(workLength);
        try
        {
            try
            {
                result = Minimize(
                    model, initialParameters, targets, maximumIterations,
                    rentedOutputs.AsSpan(0, rowCount),
                    rentedResiduals is null ? [] : rentedResiduals.AsSpan(0, rowCount),
                    rentedJacobian is null ? [] : rentedJacobian.AsSpan(0, jacobianLength),
                    rentedWork is null ? [] : rentedWork.AsSpan(0, workLength),
                    cancellationToken);
                failure = null;
                return true;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                result = null;
                failure = new LevenbergMarquardtFailure(exception.Message);
                return false;
            }
        }
        finally
        {
            ArrayPool<double>.Shared.Return(rentedOutputs);
            if (rentedResiduals is not null)
                ArrayPool<double>.Shared.Return(rentedResiduals);
            if (rentedJacobian is not null)
                ArrayPool<double>.Shared.Return(rentedJacobian);
            if (rentedWork is not null)
                ArrayPool<double>.Shared.Return(rentedWork);
        }
    }

    private static LevenbergMarquardtResult Minimize(
        AD.Execution model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets,
        int maximumIterations, Span<double> modelValues, Span<double> residuals,
        Span<double> jacobian, Span<double> work, CancellationToken cancellationToken)
    {
        const double tolerance = 1e-15;
        var rowCount = model.RowCount;
        var parameterCount = model.ParameterCount;

        if (maximumIterations == 0)
        {
            model.Evaluate(initialParameters, modelValues);
            var initialError = SumSquaredResiduals(targets, modelValues);
            cancellationToken.ThrowIfCancellationRequested();
            if (double.IsInfinity(initialError))
                throw new ArithmeticException("The final residual sum of squares is infinite.");

            return new LevenbergMarquardtResult(
                ValueArray.FromOwnedArray(initialParameters.ToArray()), initialError / rowCount);
        }

        var matrixLength = parameterCount * parameterCount;
        var offset = 0;
        var hessian = work.Slice(offset, matrixLength);
        offset += matrixLength;
        var lower = work.Slice(offset, matrixLength);
        offset += matrixLength;
        var parameters = work.Slice(offset, parameterCount);
        offset += parameterCount;
        var trial = work.Slice(offset, parameterCount);
        offset += parameterCount;
        var gradient = work.Slice(offset, parameterCount);
        offset += parameterCount;
        var step = work.Slice(offset, parameterCount);

        initialParameters.CopyTo(parameters);
        model.EvaluateWithJacobian(parameters, modelValues, jacobian);
        var error = ComputeResidualsAndSumSquares(targets, modelValues, residuals);

        double damping = 0;
        for (var iteration = 0; iteration < maximumIterations && error > tolerance; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (iteration > 0)
            {
                model.EvaluateWithJacobian(parameters, modelValues, jacobian);
                ComputeResiduals(targets, modelValues, residuals);
            }

            // Gradient of RSS/2 is -J^T * (y - f) = J^T * (f - y); Hessian approximation is J^T * J.
            var gradientNorm = 0.0;
            for (var j = 0; j < parameterCount; j++)
            {
                var colJ = jacobian.Slice(j * rowCount, rowCount);
                var g = -TensorPrimitives.Dot(colJ, residuals);
                gradient[j] = g;
                var absG = Math.Abs(g);
                if (!double.IsFinite(absG))
                    throw new ArithmeticException("The least-squares gradient is non-finite.");
                if (absG > gradientNorm)
                    gradientNorm = absG;
            }

            if (gradientNorm <= tolerance)
                break;

            for (var j = 0; j < parameterCount; j++)
            {
                var colJ = jacobian.Slice(j * rowCount, rowCount);
                var rowOffset = j * parameterCount;
                hessian[rowOffset + j] = TensorPrimitives.SumOfSquares(colJ);
                for (var k = j + 1; k < parameterCount; k++)
                {
                    var dot = TensorPrimitives.Dot(colJ, jacobian.Slice(k * rowCount, rowCount));
                    hessian[rowOffset + k] = dot;
                    hessian[(k * parameterCount) + j] = dot;
                }
            }

            if (iteration == 0)
            {
                var maxDiagonal = hessian[0];
                for (var j = 1; j < parameterCount; j++)
                {
                    var diag = hessian[(j * parameterCount) + j];
                    if (diag > maxDiagonal || double.IsNaN(diag))
                        maxDiagonal = diag;
                }

                damping = 1e-3 * maxDiagonal;
            }

            var parameterNorm = ScaledL2Norm(parameters);
            var accepted = false;
            double multiplier = 2;
            for (var retry = 0; retry < 64 && double.IsFinite(damping); retry++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TrySolveDampedSystem(hessian, gradient, damping, parameterCount, lower, step))
                {
                    damping = damping > 0.0 ? damping * multiplier : double.Epsilon;
                    multiplier *= 2;
                    continue;
                }

                if (ScaledL2Norm(step) <= tolerance * (parameterNorm + tolerance))
                    break;

                for (var j = 0; j < parameterCount; j++)
                    trial[j] = parameters[j] + step[j];

                model.Evaluate(trial, modelValues);
                var trialError = SumSquaredResiduals(targets, modelValues);
                var predictedReduction = 0.0;
                for (var j = 0; j < parameterCount; j++)
                    predictedReduction += step[j] * ((damping * step[j]) - gradient[j]);

                if (trialError < error && predictedReduction > 0)
                {
                    var gain = (error - trialError) / predictedReduction;
                    trial.CopyTo(parameters);
                    error = trialError;
                    // Nielsen's damping update for accepted steps (Madsen et al., 2004, Eq. 2.21).
                    // Reuse its lower bound if overflow makes the gain non-finite.
                    const double minimumDampingFactor = 1.0 / 3.0;
                    damping *= double.IsFinite(gain)
                        ? Math.Max(minimumDampingFactor, 1 - Math.Pow((2 * gain) - 1, 3))
                        : minimumDampingFactor;
                    accepted = true;
                    break;
                }

                damping *= multiplier;
                multiplier *= 2;
            }

            if (!accepted)
                break;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (double.IsInfinity(error))
            throw new ArithmeticException("The final residual sum of squares is infinite.");

        return new LevenbergMarquardtResult(ValueArray.FromOwnedArray(parameters.ToArray()), error / rowCount);
    }

    private static double ComputeResidualsAndSumSquares(
        ReadOnlySpan<double> targets, ReadOnlySpan<double> modelValues, Span<double> residuals)
    {
        var sumVec = Vector<double>.Zero;
        var i = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(targets.Length);
        for (; i < vectorizedCount; i += Vector<double>.Count)
        {
            var diff = new Vector<double>(targets.Slice(i)) - new Vector<double>(modelValues.Slice(i));
            diff.CopyTo(residuals.Slice(i));
            sumVec += diff * diff;
        }

        var sum = Vector.Sum(sumVec);
        for (; i < targets.Length; i++)
        {
            var diff = targets[i] - modelValues[i];
            residuals[i] = diff;
            sum += diff * diff;
        }

        return sum;
    }

    private static void ComputeResiduals(
        ReadOnlySpan<double> targets, ReadOnlySpan<double> modelValues, Span<double> residuals)
    {
        TensorPrimitives.Subtract(targets, modelValues, residuals);
    }

    private static double SumSquaredResiduals(ReadOnlySpan<double> targets, ReadOnlySpan<double> modelValues)
    {
        var sumVec = Vector<double>.Zero;
        var i = 0;
        var vectorizedCount = TensorPrimitivesEx.VectorizedCount(targets.Length);
        for (; i < vectorizedCount; i += Vector<double>.Count)
        {
            var diff = new Vector<double>(targets.Slice(i)) - new Vector<double>(modelValues.Slice(i));
            sumVec += diff * diff;
        }

        var sum = Vector.Sum(sumVec);
        for (; i < targets.Length; i++)
        {
            var diff = targets[i] - modelValues[i];
            sum += diff * diff;
        }

        return sum;
    }

    private static double ScaledL2Norm(ReadOnlySpan<double> values)
    {
        var maxAbs = 0.0;
        for (var i = 0; i < values.Length; i++)
        {
            var abs = Math.Abs(values[i]);
            if (double.IsNaN(abs))
                return double.NaN;
            if (abs > maxAbs)
                maxAbs = abs;
        }

        if (maxAbs == 0.0 || double.IsInfinity(maxAbs))
            return maxAbs;

        var sum = 0.0;
        for (var i = 0; i < values.Length; i++)
        {
            // Divide directly so subnormal maxAbs values do not overflow 1.0 / maxAbs to +Infinity.
            var scaled = values[i] / maxAbs;
            sum += scaled * scaled;
        }

        return maxAbs * Math.Sqrt(sum);
    }

    private static bool TrySolveDampedSystem(
        ReadOnlySpan<double> hessian,
        ReadOnlySpan<double> gradient,
        double damping,
        int n,
        Span<double> lower,
        Span<double> step)
    {
        if (n == 1)
        {
            step[0] = -gradient[0] / (hessian[0] + damping);
            return true;
        }

        // Factor symmetric (H + damping * I) = L * L^T using the lower triangle of `lower`.
        for (var i = 0; i < n; i++)
        {
            var rowI = i * n;
            for (var j = 0; j < i; j++)
            {
                var rowJ = j * n;
                var sum = hessian[rowI + j];
                for (var k = 0; k < j; k++)
                    sum -= lower[rowI + k] * lower[rowJ + k];

                lower[rowI + j] = sum / lower[rowJ + j];
            }

            var diag = hessian[rowI + i] + damping;
            for (var k = 0; k < i; k++)
            {
                var l = lower[rowI + k];
                diag -= l * l;
            }

            if (!(diag > 0.0) || !double.IsFinite(diag))
                return false;

            lower[rowI + i] = Math.Sqrt(diag);
        }

        // Forward substitution: L * y = -gradient
        for (var i = 0; i < n; i++)
        {
            var rowI = i * n;
            var sum = -gradient[i];
            for (var k = 0; k < i; k++)
                sum -= lower[rowI + k] * step[k];

            step[i] = sum / lower[rowI + i];
        }

        // Backward substitution: L^T * step = y
        for (var i = n - 1; i >= 0; i--)
        {
            var sum = step[i];
            for (var k = i + 1; k < n; k++)
                sum -= lower[(k * n) + i] * step[k];

            step[i] = sum / lower[(i * n) + i];
        }

        return true;
    }

    private static void ValidateArguments(
        AD.Execution model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets, int maximumIterations)
    {
        model.ThrowIfDisposed();
        if (model.ParameterCount == 0)
            throw new ArgumentException("The model must have at least one parameter.", nameof(model));

        if (initialParameters.Length != model.ParameterCount)
        {
            throw new ArgumentException(
                $"Expected {model.ParameterCount} initial parameters but received {initialParameters.Length}.",
                nameof(initialParameters));
        }

        if (targets.Length != model.RowCount)
        {
            throw new ArgumentException(
                $"Expected {model.RowCount} target values but received {targets.Length}.",
                nameof(targets));
        }

        if (maximumIterations < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumIterations), maximumIterations, "The maximum number of iterations must not be negative.");
        }
    }
}

internal sealed record LevenbergMarquardtResult(ValueArray<double> Parameters, double MeanSquaredError);

internal sealed record LevenbergMarquardtFailure(string Message);
