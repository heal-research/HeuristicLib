using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class CycleOperatorTests
{
    [Fact]
    public void CycleWith_TakesTurnsPerCall()
    {
        var mutator = Scope().Resolve(new Add(1).CycleWith(new Add(2), new Add(3)));

        Enumerable.Range(0, 5).Select(_ => mutator.Mutate(Vectors(0), Rng()).Numbers()[0]).ShouldBe([1, 2, 3, 1, 2]);
    }

    [Fact]
    public void CycleWith_ATriggerDecidesTheLengthOfATurn()
    {
        var mutator = Scope().Resolve(new Add(1).CycleWith(new Add(2), Trigger.EveryNthIteration(3)));

        Enumerable.Range(0, 8).Select(_ => mutator.Mutate(Vectors(0), Rng()).Numbers()[0]).ShouldBe([1, 1, 1, 2, 2, 2, 1, 1]);
    }

    [Fact]
    public void AClockThatMovesBeforeTheFirstCall_DoesNotShortenTheFirstTurn()
    {
        // As in an algorithm that evaluates before every generation and mutates three times in each.
        var generations = new Counter();
        var scope = Scope();
        var mutator = scope.Resolve(new Add(1).CycleWith(new Add(2), Trigger.OnChange(new CounterClock(generations))));
        var advance = scope.Resolve(new Add(0).Counted(generations));

        var turns = Enumerable.Range(0, 3).SelectMany(_ =>
        {
            advance.Mutate(Vectors(0), Rng());
            return Enumerable.Range(0, 3).Select(_ => mutator.Mutate(Vectors(0), Rng()).Numbers()[0]).ToArray();
        });

        turns.ShouldBe([1, 1, 1, 2, 2, 2, 1, 1, 1]);
    }
}
