using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.MachineLearning;

public sealed class DataSchemaSpecs
{
    [Fact]
    public void ASchemaIsReadFromATableOrWrittenByHand()
    {
        var data = new DataFrame(
        [
            new Series<double>("speed", [1.5, 2.5]),
            Series.FromRows("spectrum", [[1.0, 2.0], [3.0, 4.0]]),
            new Series<bool>("isActive", [true, false])
        ]);

        var declared = new DataSchema([new("speed"), new("spectrum", shape: [2]), new("isActive", DType.Boolean)]);

        data.Schema.ShouldBe(declared);
        declared["isActive"].DType.ShouldBe(DType.Boolean);
        declared.Select("isActive", "speed").Columns.Select(column => column.Name).ShouldBe(["isActive", "speed"]);
    }

    [Fact]
    public void AFormulaTellsWhichColumnsItNeeds()
    {
        var compiled = InfixExpressionParser.Parse("distance / time + 2 * distance").Compile();
        var newRows = new DataFrame([new Series<int>("time", [2]), new Series<string>("driver", ["A"])]);

        var requiredInputs = compiled.RequiredInputs;

        requiredInputs.ShouldBe(new DataSchema([new("distance"), new("time")]));
        requiredInputs.Matches(newRows).ShouldBeFalse();
        // One message names every unsuitable column.
        var error = Should.Throw<ArgumentException>(() => requiredInputs.ThrowIfMismatched(newRows));
        error.Message.ShouldContain("Column 'distance' is missing.");
        error.Message.ShouldContain("Column 'time' must have one Float64 per row, but has one Int32 per row.");
    }
}
