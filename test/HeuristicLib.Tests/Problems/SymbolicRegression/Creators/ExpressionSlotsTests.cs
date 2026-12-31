namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Creators;

public sealed class ExpressionSlotsTests
{
    [Fact]
    public void Build_MaterializesACompletedConstruction()
    {
        var random = RandomNumberGenerator.Create(123);
        var variable = Symbols.Variable(["x0"]);
        using var builder = new ExpressionSlots(initialCapacity: 2);
        var firstChild = builder.ExpandRange(builder.Root, Symbols.Addition, out var childCount);
        childCount.ShouldBe(2);
        builder.CompleteWithTerminal(firstChild, variable.CreateNode(random));
        builder.CompleteWithTerminal(firstChild + 1, variable.CreateNode(random));

        var expression = builder.Build(random, source: null);

        expression.ToInfixString().ShouldBe("(x0 + x0)");
        expression.Length.ShouldBe(3);
    }

    [Fact]
    public void Build_RejectsAnUnfilledPosition()
    {
        using var builder = new ExpressionSlots(initialCapacity: 2);
        builder.ExpandRange(builder.Root, Symbols.Addition, out _);

        Should.Throw<InvalidOperationException>(() =>
            builder.Build(RandomNumberGenerator.Create(123), source: null));
    }

    [Fact]
    public void PositionsCannotBeCompletedOrExpandedMoreThanOnce()
    {
        var random = RandomNumberGenerator.Create(123);
        var variable = Symbols.Variable(["x0"]);
        using var builder = new ExpressionSlots(initialCapacity: 2);
        builder.CompleteWithTerminal(builder.Root, variable.CreateNode(random));

        Should.Throw<InvalidOperationException>(() =>
            builder.CompleteWithTerminal(builder.Root, variable.CreateNode(random)));
        Should.Throw<InvalidOperationException>(() =>
            builder.ExpandRange(builder.Root, Symbols.Negation, out _));
    }

    [Fact]
    public void PositionsCannotBeUsedWithAnotherBuilder()
    {
        using var first = new ExpressionSlots(initialCapacity: 2);
        using var second = new ExpressionSlots(initialCapacity: 2);

        Should.Throw<ArgumentException>(() =>
            second.ExpandRange(first.Root, Symbols.Negation, out _));
    }

    [Fact]
    public void PooledBuilder_GrowsBeyondInitialCapacityAndDisposesCleanly()
    {
        var random = RandomNumberGenerator.Create(99);
        var variable = Symbols.Variable(["x0"]);
        ExpressionTree expression;
        using (var builder = new ExpressionSlots(initialCapacity: 2))
        {
            var current = builder.Root;
            for (var i = 0; i < 40; i++)
            {
                var firstChild = builder.ExpandRange(current, Symbols.Addition, out var childCount);
                childCount.ShouldBe(2);
                builder.CompleteWithTerminal(firstChild, variable.CreateNode(random));
                current = new ExpressionSlots.Position(builder, firstChild + 1);
            }

            builder.CompleteWithTerminal(current, variable.CreateNode(random));
            expression = builder.Build(random, source: null);
        }

        expression.Length.ShouldBe(81);
    }
}
