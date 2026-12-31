using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Docs.Domains;

public sealed class ExpressionEvaluationDocumentationSpecs
{
    [Fact]
    public void ACompiledExpressionIsEvaluatedForTables()
    {
        var expression = InfixExpressionParser.Parse("2 * x + 1");
        var table = new DataFrame([new Series<double>("x", [1.0, 2.0])]);

        #region evaluate-table
        var compiled = expression.Compile();
        Series<double> predictions = compiled.Evaluate<double>(table);
        #endregion evaluate-table

        predictions.GetValues().ToArray().ShouldBe([3.0, 5.0]);

        #region evaluate-destination
        var values = new double[table.RowCount];
        compiled.Evaluate(table, values);
        #endregion evaluate-destination

        values.ShouldBe([3.0, 5.0]);
    }

    [Fact]
    public void AFormulaReadsAVectorAndAnInteger()
    {
        #region typed-formula
        var table = new DataFrame(
        [
            Series.FromRows("spectrum", [[0.0, 2.0], [4.0, 6.0]]),
            new Series<int>("count", [3, 4])
        ]);

        // The mean of each spectrum is a double, so the count becomes a double as well.
        var level = (Mean(Variable("spectrum")) + Variable("count")).Build();
        Series<double> levels = level.Evaluate<double>(table);

        // Two integers give an integer.
        var doubled = (Constant(2) * Variable("count")).Build();
        Series<int> counts = doubled.Evaluate<int>(table);

        // Each element is calculated on its own, so each row of the result is a vector.
        var centered = (Variable("spectrum") - Mean(Variable("spectrum"))).Build().Compile(table);
        Console.WriteLine(centered.ResultType);
        #endregion typed-formula

        levels.GetValues().ToArray().ShouldBe([4.0, 9.0]);
        counts.GetValues().ToArray().ShouldBe([6, 8]);
        centered.Evaluate<double>(table).Data.AsSpan().ToArray().ShouldBe([-1.0, 1.0, -1.0, 1.0]);
        PrintedOutput.Lines().ShouldBe(["Float64[2]"]);
    }

    [Fact]
    public void AFormulaSelectsBetweenTwoValues()
    {
        #region select-value
        var (speed, isBraking) = (Variable("speed"), Variable("isBraking"));
        var drag = Where(speed > Constant(10.0) & !isBraking, Square(speed), Constant(0.0)).Build();

        var table = new DataFrame(
        [
            new Series<double>("speed", [2.0, 12.0, 30.0]),
            new Series<bool>("isBraking", [false, false, true])
        ]);
        Series<double> drags = drag.Evaluate<double>(table); // 0, 144, 0
        #endregion select-value

        drags.GetValues().ToArray().ShouldBe([0.0, 144.0, 0.0]);
    }

    [Fact]
    public void AFormulaCalculatesOnlyTheBranchThatApplies()
    {
        #region select-branch
        var (total, parts) = (Variable("total"), Variable("parts"));
        var portion = If(NotEqual(parts, Constant(0)), ToInt32(total / parts), Constant(0)).Build();
        #endregion select-branch

        var table = new DataFrame([new Series<double>("total", [10.0, 7.0]), new Series<int>("parts", [4, 0])]);
        portion.Evaluate<int>(table).GetValues().ToArray().ShouldBe([2, 0]);
    }

    [Fact]
    public void AFormulaIsEvaluatedInEveryStepOfASimulation()
    {
        #region simulation
        // The acceleration of a pendulum with friction.
        var acceleration = InfixExpressionParser.Parse("-4 * sin(angle) - 0.2 * speed")
            .Compile(new DataSchema([new("angle"), new("speed")]));

        double angle = 0.5, speed = 0.0;
        const double step = 0.01;
        Span<double> result = [0.0];
        for (var i = 0; i < 100; i++)
        {
            acceleration.Evaluate([angle, speed], result, observationCount: 1);
            speed += step * result[0];
            angle += step * speed;
        }
        #endregion simulation

        double expectedAngle = 0.5, expectedSpeed = 0.0;
        for (var i = 0; i < 100; i++)
        {
            expectedSpeed += step * ((-4.0 * Math.Sin(expectedAngle)) - (0.2 * expectedSpeed));
            expectedAngle += step * expectedSpeed;
        }

        angle.ShouldBe(expectedAngle, tolerance: 1e-12);
        speed.ShouldBe(expectedSpeed, tolerance: 1e-12);
    }
}
