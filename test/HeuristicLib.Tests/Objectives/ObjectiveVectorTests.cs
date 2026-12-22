namespace HEAL.HeuristicLib.Tests.Objectives;

public class ObjectiveVectorTests
{
    [Fact]
    public void CollectionExpression_KeepsTheValuesInOrder()
    {
        ObjectiveVector none = [];
        ObjectiveVector one = [1];
        ObjectiveVector several = [2, .. one, double.PositiveInfinity];

        none.Count.ShouldBe(0);
        one.ShouldBe(new ObjectiveVector(1));
        several.ShouldBe(new ObjectiveVector(2, 1, double.PositiveInfinity));
    }

    [Fact]
    public void CollectionExpression_IsAcceptedAsAnArgument()
    {
        new TargetTerminator<int>([1, 2]).Target.ShouldBe(new ObjectiveVector(1, 2));
    }
}
