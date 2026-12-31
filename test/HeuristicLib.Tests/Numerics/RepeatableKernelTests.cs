namespace HEAL.HeuristicLib.Tests.Numerics;

// A difference in the last digit of a score can send a search down another path. The same seed therefore gives the same
// result only if equal operands always give equal bits. Many methods of TensorPrimitives choose between calculations by
// the address of the column or by the neighbors of a number.
public sealed class RepeatableKernelTests
{
    // The last rows do not fill a vector.
    private const int RowCount = 509;

    // More than one vector of any processor.
    private const int OffsetCount = 8;

    // A number that functions neither treat as special nor calculate exactly.
    private const double Scalar = 1.7;

    // Also a negative one, and one whose reciprocal is infinite.
    private static readonly double[] DerivativeScalars = [Scalar, -0.3, 1e-310];

    private static readonly double[] LeftValues = CreateValues(seed: 1);
    private static readonly double[] RightValues = CreateValues(seed: 2);

    private delegate void ColumnKernel(ReadOnlySpan<double> left, ReadOnlySpan<double> right, Span<double> result);

    public static TheoryData<Operation> Calculations => SelectOperations(info => info.Kind == OperationKind.Calculation);

    public static TheoryData<Operation> DifferentiableUnaryCalculations => SelectOperations(info => IsDifferentiable(info, arity: 1));

    public static TheoryData<Operation> DifferentiableBinaryCalculations => SelectOperations(info => IsDifferentiable(info, arity: 2));

    public static TheoryData<Operation> NumericReductions => SelectOperations(IsNumericReduction);

    [Theory]
    [MemberData(nameof(Calculations))]
    public void Values_HaveTheBitsOfTheScalarKernelInEveryColumn(Operation operation)
    {
        var info = OperationCatalog.GetInfo(operation);
        var scratch = new double[RowCount * info.ScratchSpanCount];
        if (info.Arity == 1)
        {
            var unary = OperationCatalog.GetUnary(operation);
            AssertEqualBits((left, _, result) => unary.Span(left, result, CreateScratch()), (left, _) => unary.Scalar(left));
            return;
        }

        var binary = OperationCatalog.GetBinary(operation);
        AssertEqualBits(
            (left, right, result) => binary.Span(left, right, result, CreateScratch()),
            (left, right) => binary.Scalar(left, right));
        AssertEqualBits(
            (left, _, result) => binary.SpanScalar(left, Scalar, result, CreateScratch()),
            (left, _) => binary.Scalar(left, Scalar));
        AssertEqualBits(
            (_, right, result) => binary.ScalarSpan(Scalar, right, result, CreateScratch()),
            (_, right) => binary.Scalar(Scalar, right));

        ScratchSpans CreateScratch() => new(scratch, info.ScratchSpanCount);
    }

    // The values on the right also serve as upstream.
    [Theory]
    [MemberData(nameof(DifferentiableUnaryCalculations))]
    public void UnaryDerivatives_HaveTheBitsOfTheRowAloneInEveryColumn(Operation operation)
    {
        AssertEqualBits(
            (operand, upstream, adjoints) => Differentiate(upstream, Operand.FromSpan(operand), adjoints),
            DifferentiateAlone);
        foreach (var scalar in DerivativeScalars)
        {
            AssertEqualBits(
                (_, upstream, adjoints) => Differentiate(upstream, Operand.FromScalar(scalar), adjoints),
                (_, upstream) => DifferentiateAlone(scalar, upstream));
        }

        double DifferentiateAlone(double operand, double upstream)
        {
            var adjoints = new double[1];
            Differentiate([upstream], Operand.FromSpan([operand]), adjoints);
            return adjoints[0];
        }

        void Differentiate(ReadOnlySpan<double> upstream, Operand operand, Span<double> adjoints)
        {
            var kernels = OperationCatalog.GetUnary(operation);
            var values = new double[upstream.Length];
            for (var row = 0; row < values.Length; row++)
                values[row] = kernels.Scalar(operand[row]);

            var value = operand.IsScalar ? Operand.FromScalar(values[0]) : Operand.FromSpan(values);
            var spanCount = OperationCatalog.GetInfo(operation).AdjointScratchSpanCount;
            kernels.Adjoint(upstream, operand, value, adjoints, new ScratchSpans(new double[values.Length * spanCount], spanCount));
        }
    }

    [Theory]
    [MemberData(nameof(DifferentiableBinaryCalculations))]
    public void BinaryDerivatives_HaveTheBitsOfTheRowAloneInEveryColumn(Operation operation)
    {
        foreach (var byLeft in new[] { true, false })
        {
            AssertEqualBits(
                (left, right, adjoints) => Differentiate(right, Operand.FromSpan(left), Operand.FromSpan(right), adjoints, byLeft),
                (left, right) => DifferentiateAlone(right, left, right, byLeft));
            foreach (var scalar in DerivativeScalars)
            {
                AssertEqualBits(
                    (left, upstream, adjoints) =>
                        Differentiate(upstream, Operand.FromSpan(left), Operand.FromScalar(scalar), adjoints, byLeft),
                    (left, upstream) => DifferentiateAlone(upstream, left, scalar, byLeft));
                AssertEqualBits(
                    (right, upstream, adjoints) =>
                        Differentiate(upstream, Operand.FromScalar(scalar), Operand.FromSpan(right), adjoints, byLeft),
                    (right, upstream) => DifferentiateAlone(upstream, scalar, right, byLeft));
                AssertEqualBits(
                    (_, upstream, adjoints) =>
                        Differentiate(upstream, Operand.FromScalar(Scalar), Operand.FromScalar(scalar), adjoints, byLeft),
                    (_, upstream) => DifferentiateAlone(upstream, Scalar, scalar, byLeft));
            }
        }

        double DifferentiateAlone(double upstream, double left, double right, bool byLeft)
        {
            var adjoints = new double[1];
            Differentiate([upstream], Operand.FromSpan([left]), Operand.FromSpan([right]), adjoints, byLeft);
            return adjoints[0];
        }

        void Differentiate(ReadOnlySpan<double> upstream, Operand left, Operand right, Span<double> adjoints, bool byLeft)
        {
            var kernels = OperationCatalog.GetBinary(operation);
            var values = new double[upstream.Length];
            for (var row = 0; row < values.Length; row++)
                values[row] = kernels.Scalar(left[row], right[row]);

            var value = left.IsScalar && right.IsScalar ? Operand.FromScalar(values[0]) : Operand.FromSpan(values);
            var spanCount = OperationCatalog.GetInfo(operation).AdjointScratchSpanCount;
            kernels.Adjoint(
                upstream, left, right, value, byLeft ? adjoints : [], byLeft, byLeft ? [] : adjoints, !byLeft,
                new ScratchSpans(new double[values.Length * spanCount], spanCount));
        }
    }

    // A sum depends on the order of its elements, so only the address changes here.
    [Theory]
    [MemberData(nameof(NumericReductions))]
    public void Reductions_HaveEqualBitsAtEveryAddress(Operation operation)
    {
        // Another order of the elements can give the same digits by chance, but hardly for each pair of columns.
        for (var pair = 0; pair < 8; pair++)
            AssertEqualReductions(operation, CreateValuesCloseToOne(seed: 2 * pair), CreateValuesCloseToOne(seed: (2 * pair) + 1));
    }

    private static void AssertEqualReductions(Operation operation, double[] left, double[] right)
    {
        var kernels = OperationCatalog.GetReductionUnchecked(operation);
        var leftBuffer = CreateBuffer();
        var rightBuffer = CreateBuffer();
        var leftAdjointsBuffer = CreateBuffer();
        var rightAdjointsBuffer = CreateBuffer();

        var expected = Reduce(offset: 0);
        for (var offset = 1; offset < OffsetCount; offset++)
            Reduce(offset).ShouldBe(expected, $"offset {offset}");

        long[] Reduce(int offset)
        {
            var leftColumn = Place(left, leftBuffer, offset);
            var rightColumn = Place(right, rightBuffer, OffsetCount - offset);
            var leftAdjoints = Place(new double[RowCount], leftAdjointsBuffer, offset / 2);
            var rightAdjoints = Place(new double[RowCount], rightAdjointsBuffer, offset * 3 % OffsetCount);
            var value = kernels.Value(leftColumn, rightColumn);
            double.IsFinite(value).ShouldBeTrue();
            value.ShouldNotBe(0.0);

            kernels.Adjoint?.Invoke(Scalar, leftColumn, rightColumn, value, leftAdjoints, rightAdjoints);
            return GetBits([value, .. leftAdjoints, .. rightAdjoints]);
        }
    }

    // Each offset also gets another order of the rows, and with it other neighbors.
    private static void AssertEqualBits(ColumnKernel kernel, Func<double, double, double> alone)
    {
        var random = RandomNumberGenerator.Create(3);
        var leftBuffer = CreateBuffer();
        var rightBuffer = CreateBuffer();
        var resultBuffer = CreateBuffer();
        for (var offset = 0; offset < OffsetCount; offset++)
        {
            int[] rows = [.. Enumerable.Range(0, RowCount).Shuffle(random)];
            double[] left = [.. rows.Select(row => LeftValues[row])];
            double[] right = [.. rows.Select(row => RightValues[row])];
            // Derivatives are added to what is there.
            var result = Place(new double[RowCount], resultBuffer, offset * 3 % OffsetCount);
            kernel(Place(left, leftBuffer, offset), Place(right, rightBuffer, OffsetCount - offset), result);

            GetBits(result).ShouldBe(GetBits([.. left.Zip(right, alone)]), $"offset {offset}");
        }
    }

    // A pinned array keeps its address, so the offsets reach every position relative to the boundary of a vector.
    private static double[] CreateBuffer()
    {
        return GC.AllocateArray<double>(RowCount + OffsetCount, pinned: true);
    }

    private static Span<double> Place(double[] values, double[] buffer, int offset)
    {
        var column = buffer.AsSpan(offset, values.Length);
        values.CopyTo(column);
        return column;
    }

    // A missing number has no digits that could differ.
    private static long[] GetBits(ReadOnlySpan<double> values)
    {
        var bits = new long[values.Length];
        for (var i = 0; i < bits.Length; i++)
            bits[i] = BitConverter.DoubleToInt64Bits(double.IsNaN(values[i]) ? double.NaN : values[i]);

        return bits;
    }

    // Two of three rows are ordinary. The others are close to zero, large or special, where a function can switch to
    // another calculation.
    private static double[] CreateValues(int seed)
    {
        double[] special =
        [
            0.0, -0.0, 1.0, -1.0, double.Epsilon, 1e-310, double.MaxValue, double.PositiveInfinity, double.NegativeInfinity, double.NaN
        ];
        var random = RandomNumberGenerator.Create(seed);
        var values = new double[RowCount];
        for (var row = 0; row < RowCount; row++)
        {
            var value = (2.0 * random.NextDouble()) - 1.0;
            values[row] = (row % 12) switch
            {
                0 => special[random.NextInt(special.Length)],
                3 => 0.001 * value,
                6 => 1000.0 * value,
                9 => 1e8 * value,
                _ => 10.0 * value
            };
        }

        return values;
    }

    // Also the product of all of them is an ordinary number.
    private static double[] CreateValuesCloseToOne(int seed)
    {
        var random = RandomNumberGenerator.Create(seed);
        return [.. Enumerable.Range(0, RowCount).Select(_ => 0.9 + (0.2 * random.NextDouble()))];
    }

    private static bool IsDifferentiable(NumericOperationInfo info, int arity)
    {
        return info.Kind == OperationKind.Calculation && info.Arity == arity && info.IsDifferentiable;
    }

    private static bool IsNumericReduction(NumericOperationInfo info)
    {
        return info.Kind == OperationKind.Reduction && info.Operation is not (Operation.Any or Operation.All);
    }

    private static TheoryData<Operation> SelectOperations(Func<NumericOperationInfo, bool> isSelected)
    {
        return [.. OperationCatalog.All.ToArray().Where(isSelected).Select(info => info.Operation)];
    }
}
