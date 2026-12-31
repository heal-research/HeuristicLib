namespace HEAL.HeuristicLib.Numerics;

internal delegate double UnaryScalarKernel(double value);

internal delegate void UnarySpanKernel(ReadOnlySpan<double> value, Span<double> result, ScratchSpans scratch);

internal delegate double BinaryScalarKernel(double left, double right);

internal delegate void BinarySpanScalarKernel(ReadOnlySpan<double> left, double right, Span<double> result, ScratchSpans scratch);

internal delegate void BinaryScalarSpanKernel(double left, ReadOnlySpan<double> right, Span<double> result, ScratchSpans scratch);

internal delegate void BinarySpanKernel(ReadOnlySpan<double> left, ReadOnlySpan<double> right, Span<double> result, ScratchSpans scratch);

internal delegate void UnaryAdjointKernel(ReadOnlySpan<double> upstream, Operand operand, Operand result, Span<double> operandAdjoints, ScratchSpans scratch);

internal delegate void BinaryAdjointKernel(ReadOnlySpan<double> upstream, Operand left, Operand right, Operand result, Span<double> leftAdjoints, bool leftIsActive, Span<double> rightAdjoints, bool rightIsActive, ScratchSpans scratch);

internal delegate double ReductionKernel(ReadOnlySpan<double> left, ReadOnlySpan<double> right);

/// <summary>Adds the contribution of one row to the adjoints of its elements. Those of a passive operand are empty.</summary>
internal delegate void ReductionAdjointKernel(double upstream, ReadOnlySpan<double> left, ReadOnlySpan<double> right, double result, Span<double> leftAdjoints, Span<double> rightAdjoints);

/// <remarks>
/// Both shapes always exist, because a unary operation is required to declare both.
/// </remarks>
internal readonly record struct UnaryOperationKernels(
    UnaryScalarKernel Scalar,
    UnarySpanKernel Span,
    UnaryAdjointKernel Adjoint);

/// <remarks>All four shapes always exist, because a binary operation is required to declare all four.</remarks>
internal readonly record struct BinaryOperationKernels(
    BinaryScalarKernel Scalar,
    BinarySpanScalarKernel SpanScalar,
    BinaryScalarSpanKernel ScalarSpan,
    BinarySpanKernel Span,
    BinaryAdjointKernel Adjoint);

/// <param name="Value">Calculates one row. An operation with one operand ignores <c>right</c>.</param>
/// <param name="Adjoint">The derivative for one row, or <see langword="null"/> if the operation has none.</param>
internal readonly record struct ReductionKernels(ReductionKernel Value, ReductionAdjointKernel? Adjoint);
