namespace HEAL.HeuristicLib.Tests.Composition.Algorithms;

public sealed class TriggerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonpositiveIntervalsAreRejected(int interval)
    {
        Should.Throw<InvalidOperationException>(() => ResolutionScope.Create().Resolve(Trigger.EveryNthIteration(interval)))
            .Message.ShouldContain("Interval");
    }

    [Fact]
    public void PeriodicChecksCountIndependentlyInEachConsumer()
    {
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var trigger = Trigger.EveryNthIteration(2);
        var first = scope.CreateChildScope().Resolve(trigger);
        var second = scope.CreateChildScope().Resolve(trigger);

        first.IsDue().ShouldBeFalse();
        second.IsDue().ShouldBeFalse();
        first.IsDue().ShouldBeTrue();
        first.IsDue().ShouldBeFalse();
        first.IsDue().ShouldBeTrue();
        second.IsDue().ShouldBeTrue();
    }

    [Fact]
    public void EachConsumerObservesChangesSinceItsOwnConstruction()
    {
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var version = new Counter();
        var trigger = Trigger.OnChange(version.Clock);
        var first = scope.CreateChildScope().Resolve(trigger);
        var value = scope.Results.Result(version);
        value.IncrementBy(1);
        var second = scope.CreateChildScope().Resolve(trigger);

        first.IsDue().ShouldBeTrue();
        second.IsDue().ShouldBeFalse();
        value.IncrementBy(2);
        first.IsDue().ShouldBeTrue();
        first.IsDue().ShouldBeFalse();
        second.IsDue().ShouldBeTrue();
    }
}
