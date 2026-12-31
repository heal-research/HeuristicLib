using System.Numerics.Tensors;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes;

public class ExpressionEvaluationSpecs
{
    [Fact]
    public void EvaluatingATreeDirectlyIsTheOneShotShape()
    {
        var expression = (Variable("x") * Constant(2.0) + Constant(1.0)).Build();

        expression.Evaluate<double>(CreateData()).GetValues().ToArray().ShouldBe([3.0, 5.0, 7.0]);
    }

    // Evaluating a tree compiles it first, so the same tree evaluated in a loop is compiled every time. Compiling once
    // and evaluating the compiled expression is the same call on a different receiver, which is the shape to reach for
    // whenever one expression is evaluated against more than one batch of rows.
    [Fact]
    public void CompilingOnceIsTheShapeForRepeatedEvaluation()
    {
        var expression = (Variable("x") * Constant(2.0) + Constant(1.0)).Build();
        var compiled = expression.Compile();

        foreach (var batch in new[] { CreateData(), CreateData() })
        {
            compiled.Evaluate<double>(batch).GetValues().ToArray().ShouldBe([3.0, 5.0, 7.0]);
        }
    }

    [Fact]
    public void BothShapesAgreeAndAcceptACallerSuppliedDestination()
    {
        var expression = (Variable("x") * Constant(2.0) + Constant(1.0)).Build();
        var data = CreateData();
        var compiled = expression.Compile();

        var fromTree = new double[data.RowCount];
        var fromCompiled = new double[data.RowCount];
        expression.Evaluate(data, fromTree);
        compiled.Evaluate(data, fromCompiled);

        fromCompiled.ShouldBe(fromTree);
        fromCompiled.ShouldBe(expression.Evaluate<double>(data).GetValues().ToArray());
    }

    // One step of an explicit Euler method for a pendulum with friction: the angle grows with the speed, and the speed
    // with the acceleration. A simulation evaluates one row of numbers in each step, so it needs no table.
    [Fact]
    public void PlainNumbersAreTheShapeForOneStepOfASimulation()
    {
        var acceleration = (Constant(-4.0) * Sin(Variable("angle")) - Constant(0.2) * Variable("speed")).Build();
        var compiled = acceleration.Compile(new DataSchema([new("angle"), new("speed")]));
        double angle = 0.5, speed = 1.0;
        Span<double> result = [0.0];

        compiled.Evaluate([angle, speed], result, observationCount: 1);
        (angle, speed) = (angle + 0.1 * speed, speed + 0.1 * result[0]);

        angle.ShouldBe(0.6, tolerance: 1e-15);
        speed.ShouldBe(1.0 + 0.1 * (-4.0 * Math.Sin(0.5) - 0.2), tolerance: 1e-15);
    }

    [Fact]
    public void TheTypesOfTheTableDecideTheTypeOfTheResult()
    {
        var table = new DataFrame(
        [
            Series.FromRows("spectrum", [[0.0, 0.0], [0.0, 2.0]]),
            new Series<int>("count", [3, 4])
        ]);

        Series mean = (Mean(Variable("spectrum")) + Variable("count")).Build().Evaluate(table);
        Series<int> doubled = (Constant(2) * Variable("count")).Build().Evaluate<int>(table);

        mean.Name.ShouldBe("result");
        mean.GetValues().ToArray().ShouldBe([3.0, 5.0]);
        doubled.GetValues().ToArray().ShouldBe([6, 8]);
    }

    // The type of the result is known without a row, so a destination of the right size can be prepared once.
    [Fact]
    public void ACompiledExpressionKnowsItsInputsAndTheTypeOfItsResult()
    {
        var schema = new DataSchema([new("time"), new("spectrum", DType.Float64, [2]), new("count", DType.Int32)]);
        var compiled = (Variable("spectrum") * Variable("count")).Build().Compile(schema);
        var table = new DataFrame([Series.FromRows("spectrum", [[1.0, 2.0], [3.0, 4.0]]), new Series<int>("count", [10, 20])]);

        compiled.ResultType.ShouldBe(new ExpressionType(DType.Float64, [2]));
        compiled.RequiredInputs.ShouldBe(schema.Select("spectrum", "count"));

        var destination = Tensor.CreateFromShape<double>([2, 2]);
        compiled.Evaluate(table, destination.AsTensorSpan());

        destination.ToArray().ShouldBe([10.0, 20.0, 60.0, 80.0]);
    }

    private static DataFrame CreateData() =>
        DataFrame.FromMatrix(["x"], new[,] { { 1.0 }, { 2.0 }, { 3.0 } });
}
