namespace HEAL.HeuristicLib.Tests.TestSupport;

public sealed class BoundariesTests
{
    [Fact]
    public void EachConstant_IsTheAdjacentRepresentableValue()
    {
        Boundaries.JustBelowZero.ShouldBe(Math.BitDecrement(0.0));
        Boundaries.JustAboveZero.ShouldBe(Math.BitIncrement(0.0));
        Boundaries.JustBelowOne.ShouldBe(Math.BitDecrement(1.0));
        Boundaries.JustAboveOne.ShouldBe(Math.BitIncrement(1.0));
    }
}
