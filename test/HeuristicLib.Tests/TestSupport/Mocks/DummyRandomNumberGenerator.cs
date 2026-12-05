namespace HEAL.HeuristicLib.Tests.TestSupport.Mocks;

public sealed class DummyRandomNumberGenerator : IRandomNumberGenerator
{
    public static readonly DummyRandomNumberGenerator Instance = new();
    private DummyRandomNumberGenerator() { }
    public double NextDouble() => throw new NotSupportedException();

    public ulong NextUInt64() => throw new NotSupportedException();

    public IRandomNumberGenerator Fork(ulong forkKey) => throw new NotSupportedException();
}
