using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// The one place an operation is declared. Every consumer reads this instead of switching over <see cref="Operation"/>.
/// </summary>
/// <remarks>
/// <para>
/// Adding an operation means adding one line to the declaration list. It states the value for one number, the method of
/// <see cref="TensorPrimitives"/> if there is one, and the derivative for one number if the operation has one. The loops
/// are shared. An operation that needs faster loops of its own is a type in <c>OperationDefinitions.cs</c> instead.
/// </para>
/// <para>
/// A kernel must give equal bits for equal operands, wherever they lie in a column, because a search with the same seed
/// must give the same result. Some methods of <see cref="TensorPrimitives"/> do not. <see cref="ElementaryFunctions"/>
/// replaces those.
/// </para>
/// <para>
/// Kernels are looked up separately from information, and separately per arity, so that nothing a caller receives is
/// optional. Asking for the kernels of the wrong arity is a mistake and throws rather than returning nothing.
/// </para>
/// </remarks>
internal static class OperationCatalog
{
    private static readonly Declaration[] Declarations =
    [
        Terminal<VariableDefinition>(),
        Terminal<ConstantDefinition>(),
        Terminal<ParameterDefinition>(),

        Binary<AddDefinition>(),
        Binary<SubtractDefinition>(),
        Binary<MultiplyDefinition>(),
        Binary<DivideDefinition>(),
        Binary<PowerDefinition>(),
        Binary<RootDefinition>(),
        Binary<AnalyticQuotientDefinition>(),

        Unary<NegateDefinition>(),
        Unary<ExpDefinition>(),
        Unary<LogDefinition>(),
        Unary<SqrtDefinition>(),
        Unary<AbsDefinition>(),
        Unary<SquareDefinition>(),
        Unary<CubeDefinition>(),
        Unary<CubeRootDefinition>(),
        Unary<SinDefinition>(),
        Unary<CosDefinition>(),
        Unary<TanDefinition>(),
        Unary<TanhDefinition>(),

        Unary(Operation.Sign, "sign", NumericFunctions.Sign),
        Binary(Operation.FloorDivide, "floorDivide", NumericFunctions.FloorDivide),
        // The quotient counts as constant, so the derivative by the divisor is the quotient without the remainder.
        Binary(Operation.Remainder, "remainder", NumericFunctions.Remainder, derivative: static (x, y, result) => (1.0, (result - x) / y)),
        // TensorPrimitives.Remainder calculates with the rounded quotient and returns 0 for 1 and 0.1.
        Binary(Operation.FMod, "fMod", static (x, y) => x % y, derivative: static (x, y, result) => (1.0, (result - x) / y)),
        Binary(Operation.Minimum, "minimum", Math.Min, TensorPrimitives.Min, static (x, y, _) => NumericFunctions.DifferentiateMinimum(x, y)),
        Binary(Operation.Maximum, "maximum", Math.Max, TensorPrimitives.Max, static (x, y, _) => NumericFunctions.DifferentiateMinimum(-x, -y)),

        Unary(Operation.Expm1, "expm1", NumericFunctions.Expm1, derivative: static (x, _) => Math.Exp(x)),
        Unary<ElementaryFunctions.Log2>(Operation.Log2, "log2", static (x, _) => 1.0 / (x * Math.Log(2.0))),
        Unary<ElementaryFunctions.Log10>(Operation.Log10, "log10", static (x, _) => 1.0 / Math.Log(10.0) / x),
        Unary(Operation.Log1p, "log1p", NumericFunctions.Log1p, derivative: static (x, _) => 1.0 / (1.0 + x)),
        Binary(Operation.LogAddExp, "logAddExp", NumericFunctions.LogAddExp, derivative: static (x, y, _) => (1.0 / (1.0 + Math.Exp(y - x)), 1.0 / (1.0 + Math.Exp(x - y)))),
        Binary(Operation.LogAddExp2, "logAddExp2", NumericFunctions.LogAddExp2, derivative: static (x, y, _) => (1.0 / (1.0 + Math.Pow(2.0, y - x)), 1.0 / (1.0 + Math.Pow(2.0, x - y)))),

        Unary(Operation.Asin, "asin", Math.Asin, TensorPrimitives.Asin, static (x, _) => 1.0 / Math.Sqrt((1.0 - x) * (1.0 + x))),
        Unary(Operation.Acos, "acos", Math.Acos, TensorPrimitives.Acos, static (x, _) => -1.0 / Math.Sqrt((1.0 - x) * (1.0 + x))),
        Unary(Operation.Atan, "atan", Math.Atan, TensorPrimitives.Atan, static (x, _) => 1.0 / (1.0 + (x * x))),
        Binary(Operation.Atan2, "atan2", Math.Atan2, TensorPrimitives.Atan2, NumericFunctions.DifferentiateAtan2),
        Binary(Operation.Hypot, "hypot", double.Hypot, TensorPrimitives.Hypot, NumericFunctions.DifferentiateHypot),
        Unary<ElementaryFunctions.Sinh>(
            Operation.Sinh, "sinh", static (x, _) => ElementaryFunctions.Calculate<ElementaryFunctions.Cosh>(x)),
        Unary<ElementaryFunctions.Cosh>(
            Operation.Cosh, "cosh", static (x, _) => ElementaryFunctions.Calculate<ElementaryFunctions.Sinh>(x)),
        Unary(Operation.Asinh, "asinh", Math.Asinh, TensorPrimitives.Asinh, static (x, _) => 1.0 / double.Hypot(1.0, x)),
        Unary(Operation.Acosh, "acosh", Math.Acosh, TensorPrimitives.Acosh, static (x, _) => 1.0 / (Math.Sqrt(x - 1.0) * Math.Sqrt(x + 1.0))),
        Unary(Operation.Atanh, "atanh", Math.Atanh, TensorPrimitives.Atanh, static (x, _) => 1.0 / ((1.0 - x) * (1.0 + x))),

        Unary(Operation.Floor, "floor", Math.Floor, TensorPrimitives.Floor),
        Unary(Operation.Ceil, "ceil", Math.Ceiling, TensorPrimitives.Ceiling),
        Unary(Operation.Trunc, "trunc", Math.Truncate, TensorPrimitives.Truncate),
        Unary(Operation.Round, "round", Math.Round, TensorPrimitives.Round),

        // The derivative of a reduction gets the element, the result, a number that is the same for all elements, and their count.
        Reduction(Operation.Sum, "sum", TensorPrimitives.Sum, static (_, _, _, _) => 1.0),
        Reduction(Operation.Mean, "mean", DescriptiveStatistics.Mean, static (_, _, _, count) => 1.0 / count),
        Reduction(Operation.Prod, "prod", TensorPrimitives.Product, static (x, product, others, _) => NumericFunctions.DifferentiateProduct(x, product, others), NumericFunctions.MultiplyOthersOfZero),
        Reduction(Operation.Min, "min", TensorPrimitives.Min, static (x, minimum, ties, _) => NumericFunctions.DifferentiateExtreme(x, minimum, ties), static (values, minimum) => values.Count(minimum)),
        Reduction(Operation.Max, "max", TensorPrimitives.Max, static (x, maximum, ties, _) => NumericFunctions.DifferentiateExtreme(x, maximum, ties), static (values, maximum) => values.Count(maximum)),
        Reduction(Operation.Std, "std", static values => Math.Sqrt(NumericFunctions.Variance(values)), static (x, deviation, mean, count) => NumericFunctions.DifferentiateLength(x - mean, count * deviation), static (values, _) => DescriptiveStatistics.Mean(values)),
        Reduction(Operation.Var, "var", NumericFunctions.Variance, static (x, _, mean, count) => 2.0 * (x - mean) / count, static (values, _) => DescriptiveStatistics.Mean(values)),
        Reduction(Operation.Norm, "norm", TensorPrimitives.Norm, static (x, norm, _, _) => NumericFunctions.DifferentiateLength(x, norm)),
        Reduction(Operation.ArgMin, "argMin", static values => NumericFunctions.IndexOf(values, TensorPrimitives.Min(values))),
        Reduction(Operation.ArgMax, "argMax", static values => NumericFunctions.IndexOf(values, TensorPrimitives.Max(values))),
        new(CreateInfo(Operation.Dot, "dot", OperationKind.Reduction, arity: 2, isDifferentiable: true))
        {
            Reduction = new ReductionKernels(TensorPrimitives.Dot, NumericFunctions.DifferentiateDot)
        },

        // These have other operands or results than numbers. TypedKernels calculates them.
        new(CreateInfo(Operation.Any, "any", OperationKind.Reduction, arity: 1)),
        new(CreateInfo(Operation.All, "all", OperationKind.Reduction, arity: 1)),
        new(CreateInfo(Operation.ToFloat64, "toFloat64", OperationKind.Conversion, arity: 1)),
        new(CreateInfo(Operation.ToInt32, "toInt32", OperationKind.Conversion, arity: 1)),
        new(CreateInfo(Operation.ToBoolean, "toBoolean", OperationKind.Conversion, arity: 1)),
        new(CreateInfo(Operation.Equal, "equal", OperationKind.Comparison, arity: 2)),
        new(CreateInfo(Operation.NotEqual, "notEqual", OperationKind.Comparison, arity: 2)),
        new(CreateInfo(Operation.Less, "less", OperationKind.Comparison, arity: 2)),
        new(CreateInfo(Operation.LessEqual, "lessEqual", OperationKind.Comparison, arity: 2)),
        new(CreateInfo(Operation.Greater, "greater", OperationKind.Comparison, arity: 2)),
        new(CreateInfo(Operation.GreaterEqual, "greaterEqual", OperationKind.Comparison, arity: 2)),
        new(CreateInfo(Operation.And, "and", OperationKind.Logic, arity: 2)),
        new(CreateInfo(Operation.Or, "or", OperationKind.Logic, arity: 2)),
        new(CreateInfo(Operation.Xor, "xor", OperationKind.Logic, arity: 2)),
        new(CreateInfo(Operation.Not, "not", OperationKind.Logic, arity: 1)),
        new(CreateInfo(Operation.IsFinite, "isFinite", OperationKind.Test, arity: 1)),
        new(CreateInfo(Operation.IsNaN, "isNaN", OperationKind.Test, arity: 1)),
        new(CreateInfo(Operation.IsInfinity, "isInfinity", OperationKind.Test, arity: 1)),
        new(CreateInfo(Operation.Where, "where", OperationKind.Selection, arity: 3, isDifferentiable: true)),
        new(CreateInfo(Operation.If, "if", OperationKind.Selection, arity: 3, isDifferentiable: true)),
        new(CreateInfo(Operation.Switch, "switch", OperationKind.Selection, NumericOperationInfo.VariableArity, isDifferentiable: true)),
        new(CreateInfo(Operation.CallExternal, "callExternal", OperationKind.ExternalCall, NumericOperationInfo.VariableArity) with
        {
            PayloadKind = PayloadKind.ExternalFunction
        }),
        new(CreateInfo(Operation.Element, "element", OperationKind.Indexing, arity: 1, isDifferentiable: true) with
        {
            PayloadKind = PayloadKind.Position
        }),
        new(CreateInfo(Operation.Segment, "segment", OperationKind.Indexing, arity: 1, isDifferentiable: true) with
        {
            PayloadKind = PayloadKind.Position
        })
    ];

    private static readonly NumericOperationInfo[] InfoByOperation = BuildInfo();
    private static readonly UnaryOperationKernels[] UnaryByOperation = Build(declaration => declaration.Unary);
    private static readonly BinaryOperationKernels[] BinaryByOperation = Build(declaration => declaration.Binary);
    private static readonly ReductionKernels[] ReductionByOperation = Build(declaration => declaration.Reduction);
    private static readonly NumericOperationInfo[] AllInfo = [.. Declarations.Select(declaration => declaration.Info)];

    public static ReadOnlySpan<NumericOperationInfo> All => AllInfo;

    /// <remarks>
    /// <see cref="Operation.Invalid"/> is rejected first. It is zero, and so is an unfilled slot, so comparing the
    /// stored operation alone would report the gap at index zero as a declaration of it.
    /// </remarks>
    public static bool IsDeclared(Operation operation)
    {
        if (operation == Operation.Invalid)
            return false;

        var index = (int)operation;
        return index >= 0 && index < InfoByOperation.Length && InfoByOperation[index].Operation == operation;
    }

    /// <exception cref="ArgumentException"><paramref name="operation"/> is not declared.</exception>
    public static ref readonly NumericOperationInfo GetInfo(Operation operation)
    {
        if (!IsDeclared(operation))
            throw new ArgumentException($"Operation {operation} is not a declared operation.", nameof(operation));

        return ref InfoByOperation[(int)operation];
    }

    internal static ref readonly NumericOperationInfo GetInfoUnchecked(Operation operation)
    {
        return ref InfoByOperation[(int)operation];
    }

    public static bool TryGetInfo(Operation operation, out NumericOperationInfo info)
    {
        if (!IsDeclared(operation))
        {
            info = default;
            return false;
        }

        info = InfoByOperation[(int)operation];
        return true;
    }

    /// <summary>Whether the operation has kernels, which calculate one <see cref="double"/> from one or two others.</summary>
    /// <exception cref="ArgumentException"><paramref name="operation"/> is not declared.</exception>
    public static bool HasKernels(Operation operation)
    {
        return GetInfo(operation).Arity switch
        {
            1 => UnaryByOperation[(int)operation].Scalar is not null,
            2 => BinaryByOperation[(int)operation].Scalar is not null,
            _ => false
        };
    }

    /// <exception cref="ArgumentException"><paramref name="operation"/> is not a unary operation with kernels.</exception>
    public static ref readonly UnaryOperationKernels GetUnary(Operation operation)
    {
        if (GetInfo(operation).Arity != 1 || !HasKernels(operation))
            throw new ArgumentException($"Operation {operation} is not a unary operation with kernels.", nameof(operation));

        return ref UnaryByOperation[(int)operation];
    }

    internal static ref readonly UnaryOperationKernels GetUnaryUnchecked(Operation operation)
    {
        return ref UnaryByOperation[(int)operation];
    }

    /// <exception cref="ArgumentException"><paramref name="operation"/> is not a binary operation with kernels.</exception>
    public static ref readonly BinaryOperationKernels GetBinary(Operation operation)
    {
        if (GetInfo(operation).Arity != 2 || !HasKernels(operation))
            throw new ArgumentException($"Operation {operation} is not a binary operation with kernels.", nameof(operation));

        return ref BinaryByOperation[(int)operation];
    }

    internal static ref readonly BinaryOperationKernels GetBinaryUnchecked(Operation operation)
    {
        return ref BinaryByOperation[(int)operation];
    }

    /// <summary>Returns the kernels of a reduction that gives a number. <see cref="Operation.Any"/> and <see cref="Operation.All"/> have none.</summary>
    internal static ref readonly ReductionKernels GetReductionUnchecked(Operation operation)
    {
        return ref ReductionByOperation[(int)operation];
    }

    /// <summary>
    /// Applies a binary operation to operands of which at least one is a span, choosing the matching shape.
    /// </summary>
    /// <remarks>
    /// Three shapes rather than four: two scalar operands produce a scalar rather than filling a span, and that case
    /// belongs to the caller, which has to treat a scalar result differently in any event.
    /// </remarks>
    public static void ApplyToSpan(in BinaryOperationKernels kernels, in Operand left, in Operand right, Span<double> result, ScratchSpans scratch)
    {
        if (left.IsScalar && right.IsScalar)
            throw new ArgumentException("Two scalar operands produce a scalar, which the caller applies through the scalar kernel.", nameof(left));

        if (left.IsScalar)
            kernels.ScalarSpan(left.Scalar, right.Span, result, scratch);
        else if (right.IsScalar)
            kernels.SpanScalar(left.Span, right.Scalar, result, scratch);
        else
            kernels.Span(left.Span, right.Span, result, scratch);
    }

    // The arity is supplied here rather than declared, because the constraint on each overload already fixes it and a
    // declared arity could contradict the interface.
    private static Declaration Terminal<TOperation>()
        where TOperation : ITerminalOperationDefinition
    {
        return new(CreateInfo(TOperation.Operation, TOperation.Name, OperationKind.Terminal, arity: 0, TOperation.IsDifferentiable) with
        {
            PayloadKind = TOperation.PayloadKind
        });
    }

    private static Declaration Unary<TOperation>()
        where TOperation : IUnaryOperationDefinition
    {
        return new(CreateInfo(TOperation.Operation, TOperation.Name, OperationKind.Calculation, arity: 1, TOperation.IsDifferentiable) with
        {
            ScratchSpanCount = TOperation.ScratchSpanCount,
            AdjointScratchSpanCount = TOperation.AdjointScratchSpanCount,
            Notation = TOperation.Notation
        })
        {
            Unary = new UnaryOperationKernels(TOperation.Apply, TOperation.Apply, TOperation.Adjoint)
        };
    }

    /// <param name="operation">The operation.</param>
    /// <param name="name">The name in text.</param>
    /// <param name="value">Calculates one number.</param>
    /// <param name="vector">Calculates many numbers, or <see langword="null"/> to repeat <paramref name="value"/>.</param>
    /// <param name="derivative">Gets an operand and its result, or is <see langword="null"/> if there is no derivative.</param>
    private static Declaration Unary(
        Operation operation, string name, Func<double, double> value, UnaryVectorMethod? vector = null, Func<double, double, double>? derivative = null)
    {
        vector ??= (values, result) =>
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = value(values[i]);
        };
        return new(CreateInfo(operation, name, OperationKind.Calculation, arity: 1, isDifferentiable: derivative is not null))
        {
            Unary = new UnaryOperationKernels(new UnaryScalarKernel(value), (values, result, _) => vector(values, result), Differentiate)
        };

        void Differentiate(ReadOnlySpan<double> upstream, Operand operand, Operand result, Span<double> adjoints, ScratchSpans scratch)
        {
            for (var i = 0; i < upstream.Length; i++)
                adjoints[i] += upstream[i] * derivative!(operand[i], result[i]);
        }
    }

    private static Declaration Unary<TFunction>(Operation operation, string name, Func<double, double, double> derivative)
        where TFunction : ElementaryFunctions.IFunction
    {
        return Unary(operation, name, ElementaryFunctions.Calculate<TFunction>, ElementaryFunctions.Calculate<TFunction>, derivative);
    }

    private static Declaration Binary<TOperation>()
        where TOperation : IBinaryOperationDefinition
    {
        return new(CreateInfo(TOperation.Operation, TOperation.Name, OperationKind.Calculation, arity: 2, TOperation.IsDifferentiable) with
        {
            ScratchSpanCount = TOperation.ScratchSpanCount,
            AdjointScratchSpanCount = TOperation.AdjointScratchSpanCount,
            Notation = TOperation.Notation
        })
        {
            Binary = new BinaryOperationKernels(TOperation.Apply, TOperation.Apply, TOperation.Apply, TOperation.Apply, TOperation.Adjoint)
        };
    }

    /// <param name="operation">The operation.</param>
    /// <param name="name">The name in text.</param>
    /// <param name="value">Calculates one number.</param>
    /// <param name="vector">Calculates many numbers, or <see langword="null"/> to repeat <paramref name="value"/>.</param>
    /// <param name="derivative">Gets both operands and their result, or is <see langword="null"/> if there is no derivative.</param>
    private static Declaration Binary(
        Operation operation, string name, Func<double, double, double> value, BinaryVectorMethod? vector = null, Func<double, double, double, (double Left, double Right)>? derivative = null)
    {
        vector ??= (left, right, result) =>
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = value(left[i], right[i]);
        };
        return new(CreateInfo(operation, name, OperationKind.Calculation, arity: 2, isDifferentiable: derivative is not null) with { ScratchSpanCount = 1 })
        {
            Binary = new BinaryOperationKernels(new BinaryScalarKernel(value), ApplyToSpanAndScalar, ApplyToScalarAndSpan, (left, right, result, _) => vector(left, right, result), Differentiate)
        };

        // The result cannot hold the repeated number, because its place can be the one of the other operand.
        void ApplyToSpanAndScalar(ReadOnlySpan<double> left, double right, Span<double> result, ScratchSpans scratch)
        {
            scratch[0].Fill(right);
            vector(left, scratch[0], result);
        }

        void ApplyToScalarAndSpan(double left, ReadOnlySpan<double> right, Span<double> result, ScratchSpans scratch)
        {
            scratch[0].Fill(left);
            vector(scratch[0], right, result);
        }

        void Differentiate(ReadOnlySpan<double> upstream, Operand left, Operand right, Operand result, Span<double> leftAdjoints, bool leftIsActive, Span<double> rightAdjoints, bool rightIsActive, ScratchSpans scratch)
        {
            for (var i = 0; i < upstream.Length; i++)
            {
                var (byLeft, byRight) = derivative!(left[i], right[i], result[i]);
                if (leftIsActive)
                    leftAdjoints[i] += upstream[i] * byLeft;
                if (rightIsActive)
                    rightAdjoints[i] += upstream[i] * byRight;
            }
        }
    }

    /// <param name="operation">The operation, which has one operand.</param>
    /// <param name="name">The name in text.</param>
    /// <param name="value">Calculates one row.</param>
    /// <param name="derivative">
    /// Gets an element, the result, the number from <paramref name="prepare"/> and the number of elements, or is
    /// <see langword="null"/> if there is no derivative.
    /// </param>
    /// <param name="prepare">Calculates from the elements and the result what the derivatives of all elements need.</param>
    private static Declaration Reduction(
        Operation operation, string name, Func<ReadOnlySpan<double>, double> value, Func<double, double, double, int, double>? derivative = null, Func<ReadOnlySpan<double>, double, double>? prepare = null)
    {
        return new(CreateInfo(operation, name, OperationKind.Reduction, arity: 1, isDifferentiable: derivative is not null))
        {
            Reduction = new ReductionKernels((values, _) => value(values), derivative is null ? null : (upstream, values, _, result, adjoints, _) =>
            {
                var common = prepare is null ? 0.0 : prepare(values, result);
                for (var i = 0; i < values.Length; i++)
                    adjoints[i] += upstream * derivative(values[i], result, common, values.Length);
            })
        };
    }

    private static NumericOperationInfo CreateInfo(Operation operation, string name, OperationKind kind, int arity, bool isDifferentiable = false)
    {
        return new(operation, name, kind, arity, PayloadKind.None, isDifferentiable, ScratchSpanCount: 0, AdjointScratchSpanCount: 0, OperationNotation.Function);
    }

    private static NumericOperationInfo[] BuildInfo()
    {
        var lookup = new NumericOperationInfo[HighestOperationValue() + 1];
        foreach (var info in Declarations.Select(declaration => declaration.Info))
        {
            if (lookup[(int)info.Operation].Operation != Operation.Invalid)
                throw new InvalidOperationException($"Operation {info.Operation} is declared more than once.");

            lookup[(int)info.Operation] = info;
        }

        return lookup;
    }

    private static TKernels[] Build<TKernels>(Func<Declaration, TKernels?> select)
        where TKernels : struct
    {
        var lookup = new TKernels[HighestOperationValue() + 1];
        foreach (var declaration in Declarations)
        {
            var kernels = select(declaration);
            if (kernels is not null)
                lookup[(int)declaration.Info.Operation] = kernels.Value;
        }

        return lookup;
    }

    private static int HighestOperationValue()
    {
        var highest = 0;
        foreach (var declaration in Declarations)
            highest = Math.Max(highest, (int)declaration.Info.Operation);

        return highest;
    }

    // Only the declaration list mixes arities, and it is private. What a caller receives never does.
    private readonly record struct Declaration(NumericOperationInfo Info)
    {
        internal UnaryOperationKernels? Unary { get; init; }
        internal BinaryOperationKernels? Binary { get; init; }
        internal ReductionKernels? Reduction { get; init; }
    }

    private delegate void UnaryVectorMethod(ReadOnlySpan<double> values, Span<double> result);

    private delegate void BinaryVectorMethod(ReadOnlySpan<double> left, ReadOnlySpan<double> right, Span<double> result);
}
