namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class OperationCatalogTests
{
    // The compiler makes an operation type supply every facet, but it cannot check that every opcode has a type.
    // This does.
    [Fact]
    public void EveryOpCodeIsDeclared()
    {
        var missing = Enum.GetValues<Operation>()
            .Where(operation => operation is not Operation.Invalid)
            .Where(operation => !OperationCatalog.IsDeclared(operation))
            .ToArray();

        missing.ShouldBeEmpty();
    }

    [Fact]
    public void InvalidIsNotDeclared()
    {
        OperationCatalog.IsDeclared(Operation.Invalid).ShouldBeFalse();
        Should.Throw<ArgumentException>(() => OperationCatalog.GetInfo(Operation.Invalid));
    }

    // Kernels are reached through the arity that owns them, so asking for the wrong shape is a mistake rather than
    // something a caller has to check for.
    [Fact]
    public void KernelsAreOnlyReachableThroughTheirOwnArity()
    {
        Should.Throw<ArgumentException>(() => OperationCatalog.GetUnary(Operation.Add));
        Should.Throw<ArgumentException>(() => OperationCatalog.GetBinary(Operation.Exp));
        Should.Throw<ArgumentException>(() => OperationCatalog.GetUnary(Operation.Variable));
        Should.Throw<ArgumentException>(() => OperationCatalog.GetBinary(Operation.Variable));
    }

    [Fact]
    public void EveryOperationOnNumbersExposesTheKernelsItsArityRequires()
    {
        foreach (var info in OperationCatalog.All)
        {
            OperationCatalog.HasKernels(info.Operation).ShouldBe(info.Kind == OperationKind.Calculation);
            if (info.Kind is not (OperationKind.Calculation or OperationKind.Terminal))
            {
                Should.Throw<ArgumentException>(() => OperationCatalog.GetUnary(info.Operation));
                Should.Throw<ArgumentException>(() => OperationCatalog.GetBinary(info.Operation));
                continue;
            }

            switch (info.Arity)
            {
                case 0:
                    info.IsTerminal.ShouldBeTrue();
                    break;
                case 1:
                    OperationCatalog.GetUnary(info.Operation).Scalar.ShouldNotBeNull();
                    OperationCatalog.GetUnary(info.Operation).Span.ShouldNotBeNull();
                    break;
                case 2:
                    var binary = OperationCatalog.GetBinary(info.Operation);
                    binary.Scalar.ShouldNotBeNull();
                    binary.SpanScalar.ShouldNotBeNull();
                    binary.ScalarSpan.ShouldNotBeNull();
                    binary.Span.ShouldNotBeNull();
                    break;
                default:
                    throw new InvalidOperationException($"{info.Operation} has an unexpected arity {info.Arity}.");
            }
        }
    }

    // Opcode values are never reused, so the lookup arrays span the values rather than their count and gaps are
    // expected. This fails if numbering ever becomes sparse enough for that to stop being cheap, which is the point
    // at which a dense remap would be needed instead.
    [Fact]
    public void TheOpCodeSpaceStaysDenseEnoughToIndexDirectly()
    {
        var declared = OperationCatalog.All.Length;
        var highest = 0;
        foreach (var info in OperationCatalog.All)
            highest = Math.Max(highest, (int)info.Operation);

        (highest + 1).ShouldBeLessThanOrEqualTo(declared * 4);
    }

    [Fact]
    public void GapsInTheOpCodeSpaceAreNotDeclared()
    {
        var declaredValues = OperationCatalog.All.ToArray().Select(info => (int)info.Operation).ToHashSet();
        var gaps = Enumerable.Range(1, declaredValues.Max()).Where(value => !declaredValues.Contains(value)).ToArray();

        gaps.ShouldNotBeEmpty("the opcode space is expected to have gaps, so this test should be exercising them");
        foreach (var gap in gaps)
        {
            OperationCatalog.IsDeclared((Operation)gap).ShouldBeFalse($"opcode {gap} is a gap.");
            Should.Throw<ArgumentException>(() => OperationCatalog.GetInfo((Operation)gap));
        }
    }

    [Fact]
    public void EveryOperationHasAName()
    {
        foreach (var info in OperationCatalog.All)
            info.Name.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(Operation.Log, 1)]
    [InlineData(Operation.Negate, 1)]
    [InlineData(Operation.Add, 2)]
    [InlineData(Operation.AnalyticQuotient, 2)]
    [InlineData(Operation.Variable, 0)]
    public void ArityMatchesTheOperation(Operation operation, int expected) =>
        OperationCatalog.GetInfo(operation).Arity.ShouldBe(expected);

    // A fact rather than a theory because the payload kind is internal, and a public theory cannot take it as a
    // parameter. The cases are the same.
    [Fact]
    public void PayloadKindMatchesTheOperation()
    {
        AssertPayloadKind(Operation.Variable, PayloadKind.VariableReference);
        AssertPayloadKind(Operation.Constant, PayloadKind.Constant);
        AssertPayloadKind(Operation.Parameter, PayloadKind.Parameter);
        AssertPayloadKind(Operation.Multiply, PayloadKind.None);

        static void AssertPayloadKind(Operation operation, PayloadKind expected) =>
            OperationCatalog.GetInfo(operation).PayloadKind.ShouldBe(expected);
    }

    [Theory]
    [InlineData(Operation.Variable, true)]
    [InlineData(Operation.Constant, true)]
    [InlineData(Operation.Add, false)]
    public void TerminalsAreRecognized(Operation operation, bool expected) =>
        OperationCatalog.GetInfo(operation).IsTerminal.ShouldBe(expected);

    // Only Root builds an intermediate span, and the interpreter sizes its workspace from
    // this, so a wrong value here would corrupt evaluation rather than merely waste memory.
    [Theory]
    [InlineData(Operation.Root, 1)]
    [InlineData(Operation.AnalyticQuotient, 0)]
    [InlineData(Operation.Add, 0)]
    [InlineData(Operation.Power, 0)]
    public void ScratchSpanCountMatchesTheOperation(Operation operation, int expected) =>
        OperationCatalog.GetInfo(operation).ScratchSpanCount.ShouldBe(expected);

    [Theory]
    [InlineData(Operation.Add, 3.0, 4.0, 7.0)]
    [InlineData(Operation.Subtract, 3.0, 4.0, -1.0)]
    [InlineData(Operation.Multiply, 3.0, 4.0, 12.0)]
    [InlineData(Operation.Divide, 3.0, 4.0, 0.75)]
    public void BinaryKernelsComputeTheirOperation(Operation operation, double left, double right, double expected) =>
        OperationCatalog.GetBinary(operation).Scalar(left, right).ShouldBe(expected);

    // Rendering an expression reads the name and the notation from here, so a wrong notation would print a binary
    // function as though it were an operator.
    [Fact]
    public void NameAndNotationMatchTheOperation()
    {
        AssertNameAndNotation(Operation.Add, "+", OperationNotation.Infix);
        AssertNameAndNotation(Operation.Divide, "/", OperationNotation.Infix);
        AssertNameAndNotation(Operation.Power, "pow", OperationNotation.Function);
        AssertNameAndNotation(Operation.AnalyticQuotient, "aq", OperationNotation.Function);
        AssertNameAndNotation(Operation.Exp, "exp", OperationNotation.Function);
        AssertNameAndNotation(Operation.CubeRoot, "cbrt", OperationNotation.Function);

        static void AssertNameAndNotation(Operation operation, string name, OperationNotation notation)
        {
            ref readonly var info = ref OperationCatalog.GetInfo(operation);
            info.Name.ShouldBe(name);
            info.Notation.ShouldBe(notation);
        }
    }

    [Fact]
    public void OnlyBinaryOperationsUseInfixNotation()
    {
        foreach (var info in OperationCatalog.All)
        {
            if (info.Notation == OperationNotation.Infix)
                info.Arity.ShouldBe(2, $"{info.Operation} is written between its operands.");
        }
    }

    [Theory]
    [InlineData(Operation.Negate, 3.0, -3.0)]
    [InlineData(Operation.Square, 3.0, 9.0)]
    [InlineData(Operation.Cube, 3.0, 27.0)]
    [InlineData(Operation.Abs, -3.0, 3.0)]
    public void UnaryKernelsComputeTheirOperation(Operation operation, double value, double expected) =>
        OperationCatalog.GetUnary(operation).Scalar(value).ShouldBe(expected);

    [Fact]
    public void Cube_SpanMatchesScalarAcrossValues()
    {
        double[] values = [-3.5, -1.0, -0.0, 0.0, 0.1, 1.3, 2.7, double.PositiveInfinity, double.NaN];
        var spanResult = new double[values.Length];
        var kernel = OperationCatalog.GetUnary(Operation.Cube);

        kernel.Span(values, spanResult, default);

        for (var i = 0; i < values.Length; i++)
        {
            var expected = kernel.Scalar(values[i]);
            BitConverter.DoubleToInt64Bits(spanResult[i]).ShouldBe(BitConverter.DoubleToInt64Bits(expected));
        }
    }

    [Fact]
    public void AnalyticQuotient_AdjointAvoidsOverflowForExtremeFiniteValues()
    {
        var builder = new HEAL.HeuristicLib.Numerics.AutomaticDifferentiation.Builder();
        var right = builder.Parameter();
        var expr = builder.Multiply(
            builder.Constant(1e-200),
            builder.AnalyticQuotient(builder.Constant(1e308), right));
        using var execution = builder.Build(expr).CreateExecution([], rowCount: 1);

        var outputs = new double[1];
        var jacobian = new double[1];
        execution.EvaluateWithJacobian([2.0], outputs, jacobian);

        var expected = -(((1e-200 * 1e308) * 2.0) / (Math.Sqrt(5.0) * 5.0));
        double.IsFinite(jacobian[0]).ShouldBeTrue();
        jacobian[0].ShouldBe(expected);
    }

    // x, p and the derivative of x * f(p) by p. The numerator of the division is the last number.
    // All of them are powers of two or small multiples, so the expected derivatives are exact.
    public static TheoryData<Operation, double, double, double, double> DerivativesAtTheEdgeOfTheNumberRange => new()
    {
        { Operation.Square, Math.ScaleB(1.0, 1023), 0.25, Math.ScaleB(1.0, 1022), 0.0 },
        { Operation.Square, Math.ScaleB(1.0, 1023), 0.0, 0.0, 0.0 },
        { Operation.Square, 0.0, Math.ScaleB(1.0, 1023), 0.0, 0.0 },
        { Operation.Cube, Math.ScaleB(1.0, 1023), 0.25, Math.ScaleB(3.0, 1019), 0.0 },
        { Operation.Cube, 0.0, Math.ScaleB(1.0, 600), 0.0, 0.0 },
        { Operation.Cube, Math.ScaleB(1.0, 900), Math.ScaleB(1.0, -600), Math.ScaleB(3.0, -300), 0.0 },
        { Operation.Divide, Math.ScaleB(1.0, 1023), 2.0, Math.ScaleB(-1.0, 1022), 2.0 },
        { Operation.Divide, Math.ScaleB(1.0, -700), Math.ScaleB(1.0, -500), Math.ScaleB(-1.0, -200), Math.ScaleB(1.0, -500) },
        { Operation.Divide, Math.ScaleB(1.0, 600), Math.ScaleB(1.0, 500), Math.ScaleB(-1.0, -500), Math.ScaleB(1.0, -100) },
        { Operation.Divide, Math.ScaleB(1.0, -560), Math.ScaleB(1.0, -500), Math.ScaleB(-1.0, 490), Math.ScaleB(1.0, 50) },
        { Operation.Divide, Math.ScaleB(1.0, -600), Math.ScaleB(1.0, -500), Math.ScaleB(-1.0, 500), Math.ScaleB(1.0, 100) }
    };

    // Another order of the multiplications can give infinity, zero or NaN on the way, although x * f'(p) is an ordinary number.
    [Theory]
    [MemberData(nameof(DerivativesAtTheEdgeOfTheNumberRange))]
    public void Adjoint_IsCorrectAtTheEdgeOfTheNumberRange(
        Operation operation, double x, double p, double expected, double numerator)
    {
        // Vectors and a few rows that do not fill one
        double[] upstream = [.. Enumerable.Repeat(x, 9)];
        double[] column = [.. Enumerable.Repeat(p, upstream.Length)];
        double[] expectedColumn = [.. Enumerable.Repeat(expected, upstream.Length)];

        Differentiate(Operand.FromScalar(p)).ShouldBe(expectedColumn);
        Differentiate(Operand.FromSpan(column)).ShouldBe(expectedColumn);

        double[] Differentiate(Operand operand)
        {
            var adjoints = new double[upstream.Length];
            var isDivision = operation == Operation.Divide;
            var value = isDivision ? numerator / p : OperationCatalog.GetUnary(operation).Scalar(p);
            double[] values = [.. Enumerable.Repeat(value, upstream.Length)];
            var result = operand.IsScalar ? Operand.FromScalar(value) : Operand.FromSpan(values);
            if (isDivision)
            {
                OperationCatalog.GetBinary(operation).Adjoint(
                    upstream, Operand.FromScalar(numerator), operand, result, [], false, adjoints, true, default);
            }
            else
            {
                OperationCatalog.GetUnary(operation).Adjoint(upstream, operand, result, adjoints, default);
            }

            return adjoints;
        }
    }

    [Fact]
    public void AnalyticQuotient_AdjointMatchesAllOperandShapes()
    {
        double[] x = [1.5, -2.0, 0.25, 3.0, -0.5, 4.0];
        var builder = new HEAL.HeuristicLib.Numerics.AutomaticDifferentiation.Builder();
        var input = builder.Input();
        var p1 = builder.Parameter();
        var p2 = builder.Parameter();

        var ss = builder.AnalyticQuotient(p1, p2);
        var vs = builder.AnalyticQuotient(builder.Add(input, p1), p2);
        var sv = builder.AnalyticQuotient(p1, builder.Add(input, p2));
        var vv = builder.AnalyticQuotient(builder.Add(input, p1), builder.Add(input, p2));
        var program = builder.Build(builder.Add(builder.Add(ss, vs), builder.Add(sv, vv)));
        using var execution = program.CreateExecution([x], x.Length);

        var outputs = new double[x.Length];
        var jacobian = new double[x.Length * 2];
        double[] parameters = [1.7, -0.8];
        execution.EvaluateWithJacobian(parameters, outputs, jacobian);

        for (var row = 0; row < x.Length; row++)
        {
            var (g0, g1) = (0.0, 0.0);
            AddAq(parameters[0], parameters[1], ref g0, ref g1);
            AddAq(x[row] + parameters[0], parameters[1], ref g0, ref g1);
            AddAq(parameters[0], x[row] + parameters[1], ref g0, ref g1);
            AddAq(x[row] + parameters[0], x[row] + parameters[1], ref g0, ref g1);

            jacobian[row].ShouldBe(g0, 1e-13);
            jacobian[x.Length + row].ShouldBe(g1, 1e-13);
        }

        static void AddAq(double a, double b, ref double da, ref double db)
        {
            var onePlusB2 = 1.0 + (b * b);
            var root = Math.Sqrt(onePlusB2);
            da += 1.0 / root;
            db -= (a * b) / (root * onePlusB2);
        }
    }
}
