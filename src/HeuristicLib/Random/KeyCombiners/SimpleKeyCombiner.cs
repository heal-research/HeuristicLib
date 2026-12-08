namespace HEAL.HeuristicLib.Random;

public sealed class SimpleKeyCombiner : IKeyCombiner
{
    public ulong Combine(ulong parentKey, ulong childKey)
    {
        unchecked
        {
            // Multiplying only the parent key makes the order of the keys matter, and adding one keeps a zero key from
            // combining to zero again.
            return ((parentKey + 1) * 0x9E3779B97F4A7C15UL) + childKey;
        }
    }
}
