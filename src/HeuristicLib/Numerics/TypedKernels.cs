using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>Calculates what the kernels of <see cref="OperationCatalog"/> cannot: integers, Boolean values and conversions.</summary>
/// <remarks>
/// A method that starts with <c>Try</c> returns <see langword="false"/> if the result type cannot represent a result. The
/// results are then unusable. It throws no exception, because a search meets such formulas in its ordinary course.
/// </remarks>
internal static class TypedKernels
{
    private interface IInt32Operation
    {
        /// <summary>Returns the exact result, or any number outside the range of <see cref="int"/> if the exact one is outside.</summary>
        static abstract long Apply(long left, long right);
    }

    /// <summary>Whether the operation gives an <see cref="int"/> if its operands consist of integers.</summary>
    internal static bool HasInt32Form(Operation operation)
    {
        return operation is Operation.Add or Operation.Subtract or Operation.Multiply
            or Operation.Negate or Operation.Abs or Operation.Square or Operation.Cube
            or Operation.Sign or Operation.FloorDivide or Operation.Remainder or Operation.FMod
            or Operation.Minimum or Operation.Maximum
            or Operation.Sum or Operation.Prod or Operation.Min or Operation.Max or Operation.Dot;
    }

    /// <summary>Applies a calculation for which <see cref="HasInt32Form"/> holds. A unary one ignores <paramref name="right"/>.</summary>
    internal static bool TryCalculate(Operation operation, ReadOnlySpan<int> left, ReadOnlySpan<int> right, Span<int> result)
    {
        return operation switch
        {
            Operation.Add => TryCalculate<Add>(left, right, result),
            Operation.Subtract => TryCalculate<Subtract>(left, right, result),
            Operation.Multiply => TryCalculate<Multiply>(left, right, result),
            Operation.Negate => TryCalculate<Negate>(left, right, result),
            Operation.Abs => TryCalculate<Abs>(left, right, result),
            Operation.Square => TryCalculate<Square>(left, right, result),
            Operation.Cube => TryCalculate<Cube>(left, right, result),
            Operation.Sign => TryCalculate<Sign>(left, right, result),
            Operation.FloorDivide => TryCalculate<FloorDivide>(left, right, result),
            Operation.Remainder => TryCalculate<Remainder>(left, right, result),
            Operation.FMod => TryCalculate<FMod>(left, right, result),
            Operation.Minimum => TryCalculate<Minimum>(left, right, result),
            Operation.Maximum => TryCalculate<Maximum>(left, right, result),
            _ => throw new ArgumentException($"Operation {operation} does not calculate with integers.", nameof(operation))
        };
    }

    internal static void Convert(ReadOnlySpan<int> values, Span<double> result)
    {
        TensorPrimitives.ConvertTruncating(values, result);
    }

    internal static void Convert(ReadOnlySpan<bool> values, Span<double> result)
    {
        for (var i = 0; i < values.Length; i++)
            result[i] = values[i] ? 1.0 : 0.0;
    }

    internal static void Convert(ReadOnlySpan<bool> values, Span<int> result)
    {
        for (var i = 0; i < values.Length; i++)
            result[i] = values[i] ? 1 : 0;
    }

    internal static void Convert(ReadOnlySpan<int> values, Span<bool> result)
    {
        for (var i = 0; i < values.Length; i++)
            result[i] = values[i] != 0;
    }

    internal static bool TryConvert(ReadOnlySpan<double> values, Span<int> result)
    {
        var isRepresentable = true;
        for (var i = 0; i < values.Length; i++)
        {
            var truncated = Math.Truncate(values[i]);
            isRepresentable &= truncated is >= int.MinValue and <= int.MaxValue;
            result[i] = unchecked((int)truncated);
        }

        return isRepresentable;
    }

    internal static bool TryConvert(ReadOnlySpan<double> values, Span<bool> result)
    {
        var isRepresentable = true;
        for (var i = 0; i < values.Length; i++)
        {
            isRepresentable &= double.IsFinite(values[i]);
            result[i] = values[i] != 0.0;
        }

        return isRepresentable;
    }

    /// <summary>Applies a reduction for which <see cref="HasInt32Form"/> holds to one row. Only the final result must be an <see cref="int"/>.</summary>
    /// <remarks>A reduction with one operand ignores <paramref name="right"/>.</remarks>
    internal static bool TryReduce(Operation operation, ReadOnlySpan<int> left, ReadOnlySpan<int> right, out int result)
    {
        var exact = operation switch
        {
            Operation.Sum => Sum(left),
            Operation.Prod => Product(left),
            Operation.Min => TensorPrimitives.Min(left),
            Operation.Max => TensorPrimitives.Max(left),
            Operation.Dot => Dot(left, right),
            _ => throw new ArgumentException($"Operation {operation} does not reduce integers.", nameof(operation))
        };

        result = unchecked((int)exact);
        return result == exact;
    }

    /// <summary>Whether one element, or every element, of one row is true.</summary>
    internal static bool Reduce(Operation operation, ReadOnlySpan<bool> values)
    {
        return operation == Operation.Any ? values.Contains(true) : !values.Contains(false);
    }

    /// <summary>Compares numbers. The conversion of an <see cref="int"/> is exact, so it has no form of its own.</summary>
    internal static void Compare(Operation operation, ReadOnlySpan<double> left, ReadOnlySpan<double> right, Span<bool> result)
    {
#pragma warning disable S1244 // these operations mean the exact value
        Combine(left, right, result, operation switch
        {
            Operation.Equal => static (x, y) => x == y,
            Operation.NotEqual => static (x, y) => x != y,
            Operation.Less => static (x, y) => x < y,
            Operation.LessEqual => static (x, y) => x <= y,
            Operation.Greater => static (x, y) => x > y,
            Operation.GreaterEqual => static (x, y) => x >= y,
            _ => throw new ArgumentException($"Operation {operation} does not compare numbers.", nameof(operation))
        });
#pragma warning restore S1244
    }

    /// <summary>Applies a logic operation, or compares whether Boolean values are equal. <see cref="Operation.Not"/> ignores <paramref name="right"/>.</summary>
    internal static void Combine(Operation operation, ReadOnlySpan<bool> left, ReadOnlySpan<bool> right, Span<bool> result)
    {
        Combine(left, right, result, operation switch
        {
            Operation.And => static (x, y) => x && y,
            Operation.Or => static (x, y) => x || y,
            Operation.Xor or Operation.NotEqual => static (x, y) => x != y,
            Operation.Equal => static (x, y) => x == y,
            Operation.Not => static (x, _) => !x,
            _ => throw new ArgumentException($"Operation {operation} does not combine Boolean values.", nameof(operation))
        });
    }

    internal static void Test(Operation operation, ReadOnlySpan<double> values, Span<bool> result)
    {
        switch (operation)
        {
            case Operation.IsFinite:
                TensorPrimitives.IsFinite(values, result);
                break;
            case Operation.IsNaN:
                TensorPrimitives.IsNaN(values, result);
                break;
            case Operation.IsInfinity:
                TensorPrimitives.IsInfinity(values, result);
                break;
            default:
                throw new ArgumentException($"Operation {operation} does not test numbers.", nameof(operation));
        }
    }

    internal static void Select<T>(ReadOnlySpan<bool> condition, ReadOnlySpan<T> whenTrue, ReadOnlySpan<T> whenFalse, Span<T> result)
    {
        for (var i = 0; i < result.Length; i++)
            result[i] = condition[i] ? whenTrue[i] : whenFalse[i];
    }

    private static void Combine<T>(ReadOnlySpan<T> left, ReadOnlySpan<T> right, Span<bool> result, Func<T, T, bool> combine)
    {
        for (var i = 0; i < result.Length; i++)
            result[i] = combine(left[i], right[i]);
    }

    private static long Sum(ReadOnlySpan<int> values)
    {
        var sum = 0L;
        foreach (var value in values)
            sum += value;

        return sum;
    }

    /// <summary>Returns the exact product, or any number outside the range of <see cref="int"/> if the exact one is outside.</summary>
    private static long Product(ReadOnlySpan<int> values)
    {
        if (values.Contains(0))
            return 0L;

        // Without a zero, the magnitude never decreases again.
        var product = 1L;
        foreach (var value in values)
        {
            product *= value;
            if (Math.Abs(product) > 1L + int.MaxValue)
                return product;
        }

        return product;
    }

    // Two products of large integers already leave the range of long.
    private static Int128 Dot(ReadOnlySpan<int> left, ReadOnlySpan<int> right)
    {
        var sum = Int128.Zero;
        for (var i = 0; i < left.Length; i++)
            sum += (long)left[i] * right[i];

        return sum;
    }

    private static bool TryCalculate<TOperation>(ReadOnlySpan<int> left, ReadOnlySpan<int> right, Span<int> result)
        where TOperation : struct, IInt32Operation
    {
        var lostBits = 0L;
        for (var i = 0; i < left.Length; i++)
        {
            var exact = TOperation.Apply(left[i], right[i]);
            var stored = unchecked((int)exact);
            result[i] = stored;
            lostBits |= exact ^ stored;
        }

        return lostBits == 0;
    }

    private readonly struct Add : IInt32Operation
    {
        public static long Apply(long left, long right) => left + right;
    }

    private readonly struct Subtract : IInt32Operation
    {
        public static long Apply(long left, long right) => left - right;
    }

    private readonly struct Multiply : IInt32Operation
    {
        public static long Apply(long left, long right) => left * right;
    }

    private readonly struct Negate : IInt32Operation
    {
        public static long Apply(long left, long right) => -left;
    }

    private readonly struct Abs : IInt32Operation
    {
        public static long Apply(long left, long right) => Math.Abs(left);
    }

    private readonly struct Square : IInt32Operation
    {
        public static long Apply(long left, long right) => left * left;
    }

    private readonly struct Cube : IInt32Operation
    {
        // The cube of a large int does not fit into a long. Its square is already outside the range of int.
        public static long Apply(long left, long right)
        {
            var square = left * left;
            return square > int.MaxValue ? square : square * left;
        }
    }

    private readonly struct Sign : IInt32Operation
    {
        public static long Apply(long left, long right) => Math.Sign(left);
    }

    // A division by zero has no result, so these return a number outside the range.
    private readonly struct FloorDivide : IInt32Operation
    {
        public static long Apply(long left, long right) => right == 0L ? long.MaxValue : (left - Remainder.Apply(left, right)) / right;
    }

    private readonly struct Remainder : IInt32Operation
    {
        public static long Apply(long left, long right)
        {
            var remainder = FMod.Apply(left, right);
            return remainder != 0L && remainder < 0L != right < 0L ? remainder + right : remainder;
        }
    }

    private readonly struct FMod : IInt32Operation
    {
        public static long Apply(long left, long right) => right == 0L ? long.MaxValue : left % right;
    }

    private readonly struct Minimum : IInt32Operation
    {
        public static long Apply(long left, long right) => Math.Min(left, right);
    }

    private readonly struct Maximum : IInt32Operation
    {
        public static long Apply(long left, long right) => Math.Max(left, right);
    }
}
