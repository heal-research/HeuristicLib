using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using MathNet.Numerics.Providers.LinearAlgebra;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.Numerics.LeastSquares;

internal static class LevenbergMarquardt
{
    internal static bool TryMinimize(
        AD.IDifferentiableFunction model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets,
        int maximumIterations, [NotNullWhen(true)] out LevenbergMarquardtResult? result,
        CancellationToken cancellationToken = default)
    {
        return TryMinimize(model, initialParameters, targets, maximumIterations, out result, out _, cancellationToken);
    }

    internal static bool TryMinimize(
        AD.IDifferentiableFunction model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets,
        int maximumIterations, [NotNullWhen(true)] out LevenbergMarquardtResult? result,
        [NotNullWhen(false)] out LevenbergMarquardtFailure? failure, CancellationToken cancellationToken = default)
    {
        ValidateArguments(model, initialParameters, targets, maximumIterations);
        cancellationToken.ThrowIfCancellationRequested();

        var rowCount = model.RowCount;
        var rentedOutputs = ArrayPool<double>.Shared.Rent(rowCount);
        try
        {
            return TryMinimize(
                model, initialParameters, targets, maximumIterations, rentedOutputs.AsSpan(0, rowCount), out result, out failure,
                cancellationToken);
        }
        finally
        {
            ArrayPool<double>.Shared.Return(rentedOutputs);
        }
    }

    private static bool TryMinimize(
        AD.IDifferentiableFunction model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets,
        int maximumIterations, Span<double> modelValues, [NotNullWhen(true)] out LevenbergMarquardtResult? result,
        [NotNullWhen(false)] out LevenbergMarquardtFailure? failure, CancellationToken cancellationToken)
    {
        result = null;
        failure = null;
        const double tolerance = 1e-15;
        var rowCount = model.RowCount;
        var parameterCount = model.ParameterCount;

        // Evaluate residuals first so NaN, already-converged, and zero-iteration fits never touch the Jacobian or
        // allocate quadratic parameter workspaces.
        model.Evaluate(initialParameters, modelValues);
        var error = SumSquaredResiduals(targets, modelValues);
        if (maximumIterations == 0 || !(error > tolerance))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return TryCreateResult(initialParameters, error, rowCount, out result, out failure);
        }

        var ownSums = model as ILeastSquaresFunction;
        var jacobianRowCount = ownSums is null ? rowCount : 0;
        if (Math.Max((long)jacobianRowCount, parameterCount + 4L) * parameterCount > Array.MaxLength)
        {
            failure = new LevenbergMarquardtFailure(
                $"The derivatives of {rowCount} rows by {parameterCount} parameters need too much memory.");
            return false;
        }

        var jacobianLength = jacobianRowCount * parameterCount;
        var matrixLength = parameterCount * parameterCount;
        var workLength = matrixLength + (parameterCount * 4);

        var rentedResiduals = ArrayPool<double>.Shared.Rent(rowCount);
        var rentedJacobian = ArrayPool<double>.Shared.Rent(jacobianLength);
        var rentedWork = ArrayPool<double>.Shared.Rent(workLength);
        try
        {
            var residuals = rentedResiduals.AsSpan(0, rowCount);
            var jacobian = rentedJacobian.AsSpan(0, jacobianLength);
            var work = rentedWork.AsSpan(0, workLength);

            var offset = 0;
            var hessian = work.Slice(offset, matrixLength);
            offset += matrixLength;
            var parameters = work.Slice(offset, parameterCount);
            offset += parameterCount;
            var trial = work.Slice(offset, parameterCount);
            offset += parameterCount;
            var gradient = work.Slice(offset, parameterCount);
            offset += parameterCount;
            var step = work.Slice(offset, parameterCount);
            var luMatrix = parameterCount > 1 ? new double[matrixLength] : null;
            var pivots = parameterCount > 1 ? new int[parameterCount] : null;
            var rhs = parameterCount > 1 ? new double[parameterCount] : null;

            initialParameters.CopyTo(parameters);

            double damping = 0;
            for (var iteration = 0; iteration < maximumIterations && error > tolerance; iteration++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Gradient of RSS/2 is -J^T * (y - f) = J^T * (f - y); Hessian approximation is J^T * J.
                if (ownSums is not null)
                {
                    ownSums.EvaluateSums(parameters, targets, modelValues, gradient, hessian);
                }
                else
                {
                    model.EvaluateWithJacobian(parameters, modelValues, jacobian);
                    ComputeResiduals(targets, modelValues, residuals);
                    for (var j = 0; j < parameterCount; j++)
                        gradient[j] = -Dot(jacobian.Slice(j * rowCount, rowCount), residuals);
                }

                var gradientNorm = 0.0;
                foreach (var g in gradient)
                {
                    var absG = Math.Abs(g);
                    if (!double.IsFinite(absG))
                    {
                        failure = new LevenbergMarquardtFailure("The least-squares gradient is non-finite.");
                        return false;
                    }

                    if (absG > gradientNorm)
                        gradientNorm = absG;
                }

                if (gradientNorm <= tolerance)
                    break;

                for (var j = 0; j < parameterCount && ownSums is null; j++)
                {
                    var colJ = jacobian.Slice(j * rowCount, rowCount);
                    var rowOffset = j * parameterCount;
                    hessian[rowOffset + j] = Dot(colJ, colJ);
                    for (var k = j + 1; k < parameterCount; k++)
                    {
                        var dot = Dot(colJ, jacobian.Slice(k * rowCount, rowCount));
                        hessian[rowOffset + k] = dot;
                        hessian[(k * parameterCount) + j] = dot;
                    }
                }

                if (iteration == 0)
                {
                    var maxDiagonal = double.NegativeInfinity;
                    for (var j = 0; j < parameterCount; j++)
                    {
                        var diag = hessian[(j * parameterCount) + j];
                        if (diag > maxDiagonal)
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
                    SolveDampedSystem(hessian, gradient, damping, parameterCount, luMatrix, pivots, rhs, step);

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
            return TryCreateResult(parameters, error, rowCount, out result, out failure);
        }
        finally
        {
            ArrayPool<double>.Shared.Return(rentedResiduals);
            ArrayPool<double>.Shared.Return(rentedJacobian);
            ArrayPool<double>.Shared.Return(rentedWork);
        }
    }

    private static bool TryCreateResult(
        ReadOnlySpan<double> parameters, double error, int rowCount,
        [NotNullWhen(true)] out LevenbergMarquardtResult? result, [NotNullWhen(false)] out LevenbergMarquardtFailure? failure)
    {
        if (double.IsInfinity(error))
        {
            result = null;
            failure = new LevenbergMarquardtFailure("The final residual sum of squares is infinite.");
            return false;
        }

        result = new LevenbergMarquardtResult(ValueArray.FromOwnedArray(parameters.ToArray()), error / rowCount);
        failure = null;
        return true;
    }

    internal static double Dot(ReadOnlySpan<double> left, ReadOnlySpan<double> right)
    {
        var sum = 0.0;
        for (var i = 0; i < left.Length; i++)
            sum += left[i] * right[i];
        return sum;
    }

    private static void ComputeResiduals(
        ReadOnlySpan<double> targets, ReadOnlySpan<double> modelValues, Span<double> residuals)
    {
        for (var i = 0; i < targets.Length; i++)
            residuals[i] = targets[i] - modelValues[i];
    }

    private static double SumSquaredResiduals(ReadOnlySpan<double> targets, ReadOnlySpan<double> modelValues)
    {
        var sum = 0.0;
        for (var i = 0; i < targets.Length; i++)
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

    private static void SolveDampedSystem(
        ReadOnlySpan<double> hessian,
        ReadOnlySpan<double> gradient,
        double damping,
        int n,
        double[]? luMatrix,
        int[]? pivots,
        double[]? rhs,
        Span<double> step)
    {
        if (n == 1)
        {
            step[0] = -gradient[0] / (hessian[0] + damping);
            return;
        }

        hessian.CopyTo(luMatrix);
        for (var i = 0; i < n; i++)
            luMatrix![(i * n) + i] += damping;

        for (var i = 0; i < n; i++)
            rhs![i] = -gradient[i];

        var provider = LinearAlgebraControl.Provider;
        provider.LUFactor(luMatrix!, n, pivots!);
        provider.LUSolveFactored(1, luMatrix!, n, pivots!, rhs!);
        rhs.AsSpan().CopyTo(step);
    }

    private static void ValidateArguments(
        AD.IDifferentiableFunction model, ReadOnlySpan<double> initialParameters, ReadOnlySpan<double> targets, int maximumIterations)
    {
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
