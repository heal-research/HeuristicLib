namespace HEAL.HeuristicLib;

public class NoRandomEngine : IRandomEngine
{
    public ulong NextUInt64() => throw new InvalidOperationException("No random engine cannot generate values.");
}
