namespace HEAL.HeuristicLib.Tests.Core.Random;

public class NoRandomExtensionsTests
{
    [Fact]
    public void NoRandom_ThrowsForEveryDrawAlsoAfterAFork()
    {
        var random = RandomNumberGenerator.NoRandom;

        Should.Throw<InvalidOperationException>(() => random.NextDouble());
        Should.Throw<InvalidOperationException>(() => random.NextUInt64());
        Should.Throw<InvalidOperationException>(() => random.Fork(1).NextDouble());
    }
}
