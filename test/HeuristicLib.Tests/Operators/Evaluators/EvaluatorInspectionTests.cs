using HEAL.HeuristicLib.Inspection;

namespace HEAL.HeuristicLib.Tests.Operators.Evaluators;

public class EvaluatorInspectionTests
{
    [Fact]
    public void DurationAccumulator_AllowsNegativeAdjustments()
    {
        var duration = new DurationAccumulator();

        duration.AddDuration(TimeSpan.FromSeconds(5));
        duration.AddDuration(TimeSpan.FromSeconds(-2));

        duration.CurrentDuration.ShouldBe(TimeSpan.FromSeconds(3));
    }
}
