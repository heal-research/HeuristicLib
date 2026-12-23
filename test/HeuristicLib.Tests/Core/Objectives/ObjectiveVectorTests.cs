namespace HEAL.HeuristicLib.Tests.Core.Objectives;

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

    [Fact]
    public void Add_SumsTheValuesOfEachObjective()
    {
        new ObjectiveVector(1, 2).Add([10, 20]).ShouldBe(new ObjectiveVector(11, 22));
    }

    [Theory]
    [InlineData(new[] { 1.0 }, new[] { 1.0, 2.0 })]
    [InlineData(new[] { 1.0, 2.0 }, new[] { 1.0 })]
    [InlineData(new double[0], new[] { 1.0 })]
    public void Add_RejectsVectorsOfDifferentLengths(double[] left, double[] right)
    {
        Should.Throw<ArgumentException>(() => new ObjectiveVector(left).Add(right));
    }
}
