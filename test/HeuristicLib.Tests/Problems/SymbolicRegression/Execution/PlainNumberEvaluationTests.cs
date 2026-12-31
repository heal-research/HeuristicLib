using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks the evaluation of numbers without a table.</summary>
public sealed class PlainNumberEvaluationTests
{
    [Fact]
    public void Inputs_FollowTheDeclaredColumnsOrTheFirstUse()
    {
        var expression = (Variable("b") - Variable("a")).Build();
        var schema = new DataSchema([new("a"), new("unread", DType.Float64, [2]), new("b")]);
        var destination = new double[3];

        expression.Evaluate([5.0, 3.0], destination, observationCount: 1);
        expression.Compile(schema).Evaluate([3.0, -1.0, -1.0, 5.0, 10.0, -1.0, -1.0, 30.0], destination.AsSpan(1), observationCount: 2);

        destination.ShouldBe([2.0, 2.0, 20.0]);
    }

    // One step of the classic Runge-Kutta method for a pendulum with friction against the same step in C#.
    [Fact]
    public void ARungeKuttaStep_EqualsADirectCalculation()
    {
        var acceleration = InfixExpressionParser.Parse("fixed(-4) * sin(angle) - fixed(0.2) * speed")
            .Compile(new DataSchema([new("angle"), new("speed")]));

        var actual = Step((angle, speed) =>
        {
            var result = new double[1];
            acceleration.Evaluate([angle, speed], result, observationCount: 1);
            return result[0];
        });
        var expected = Step((angle, speed) => (-4.0 * Math.Sin(angle)) - (0.2 * speed));

        actual.Angle.ShouldBe(expected.Angle, 1e-14);
        actual.Speed.ShouldBe(expected.Speed, 1e-14);

        static (double Angle, double Speed) Step(Func<double, double, double> accelerate)
        {
            const double h = 0.1;
            const double angle = 1.2;
            const double speed = -0.5;
            var (a1, s1) = (speed, accelerate(angle, speed));
            var (a2, s2) = (speed + (h / 2 * s1), accelerate(angle + (h / 2 * a1), speed + (h / 2 * s1)));
            var (a3, s3) = (speed + (h / 2 * s2), accelerate(angle + (h / 2 * a2), speed + (h / 2 * s2)));
            var (a4, s4) = (speed + (h * s3), accelerate(angle + (h * a3), speed + (h * s3)));
            return (angle + (h / 6 * (a1 + (2 * a2) + (2 * a3) + a4)), speed + (h / 6 * (s1 + (2 * s2) + (2 * s3) + s4)));
        }
    }

    [Fact]
    public void Arrays_AreReadAndWrittenRowByRow()
    {
        var schema = new DataSchema([new("m", DType.Float64, [2, 2]), new("factor")]);
        var compiled = (Variable("m") * Variable("factor")).Build().Compile(schema);
        var destination = new double[9];

        compiled.Evaluate([1.0, 2.0, 3.0, 4.0, 10.0, 5.0, 6.0, 7.0, 8.0, 100.0], destination, observationCount: 2);

        destination.ShouldBe([10.0, 20.0, 30.0, 40.0, 500.0, 600.0, 700.0, 800.0, 0.0]);
    }

    [Fact]
    public void OtherResultTypes_NeedTheirDestination()
    {
        var compiled = ToInt32(Variable("x")).Build().Compile();
        var destination = new int[2];

        compiled.Evaluate([2.9, -2.9], destination, observationCount: 2);

        destination.ShouldBe([2, -2]);
        Should.Throw<InvalidOperationException>(() => compiled.Evaluate([2.9], new double[1], observationCount: 1));
        Should.Throw<OverflowException>(() => compiled.Evaluate([double.NaN], destination, observationCount: 1)).Message.ShouldContain("ToInt32");
    }

    // inputs: exactly one number per column and row; destination: at least one place per row; count: not negative
    [Fact]
    public void WrongLengths_AreRejected()
    {
        var compiled = (Variable("a") + Variable("b")).Build().Compile();

        Should.Throw<ArgumentException>(() => compiled.Evaluate([1.0, 2.0, 3.0], new double[2], observationCount: 2)).ParamName.ShouldBe("inputs");
        Should.Throw<ArgumentException>(() => compiled.Evaluate([1.0, 2.0, 3.0], new double[2], observationCount: 1)).ParamName.ShouldBe("inputs");
        Should.Throw<ArgumentException>(() => compiled.Evaluate([1.0, 2.0, 3.0, 4.0], new double[1], observationCount: 2)).ParamName.ShouldBe("destination");
        Should.Throw<ArgumentOutOfRangeException>(() => compiled.Evaluate([], new double[1], observationCount: -1));
        Should.NotThrow(() => compiled.Evaluate([], Array.Empty<double>(), observationCount: 0));
    }

    [Fact]
    public void AnIntegerColumn_CannotBeAPlainNumber()
    {
        var compiled = Variable("x").Build().Compile(new DataSchema([new("x"), new("count", DType.Int32)]));

        Should.Throw<InvalidOperationException>(() => compiled.Evaluate([1.0, 2.0], new double[1], observationCount: 1)).Message.ShouldContain("'count'");
    }

    [Fact]
    public void ADestinationThatOverlapsTheInputs_GetsTheSameResult()
    {
        double[] storage = [1.0, 2.0, 3.0, 4.0];

        (Variable("x") * Constant(10.0)).Build().Evaluate(storage.AsSpan(0, 3), storage.AsSpan(1, 3), observationCount: 3);

        storage.ShouldBe([1.0, 10.0, 20.0, 30.0]);
    }

    [Fact]
    public void ARowOfNumbers_NeedsNoMemory()
    {
        var compiled = InfixExpressionParser.Parse("fixed(-4) * sin(angle) - fixed(0.2) * speed").Compile();
        double[] inputs = [0.5, 1.0];
        var destination = new double[1];
        compiled.Evaluate(inputs, destination, observationCount: 1);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            compiled.Evaluate(inputs, destination, observationCount: 1);

        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBe(0);
    }
}
