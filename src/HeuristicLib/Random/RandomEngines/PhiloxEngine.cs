namespace HEAL.HeuristicLib.Random;

public sealed class PhiloxEngine : IRandomEngine
{
    private ulong counter;
    private readonly ulong key;

    public PhiloxEngine(ulong key)
    {
        this.key = key;
        counter = 0;
    }

    private static ulong PhiloxRound(ulong counter, ulong key)
    {
        unchecked
        {
            var hi = Math.BigMul(counter, 0xD2B74407B1CE6E93UL, out var lo);
            return hi ^ lo ^ key;
        }
    }

    public ulong NextUInt64()
    {
        var result = PhiloxRound(counter, key);
        counter++;
        return result;
    }
}
