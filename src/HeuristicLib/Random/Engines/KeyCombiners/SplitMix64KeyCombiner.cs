namespace HEAL.HeuristicLib.Random;

public sealed class SplitMix64KeyCombiner : IKeyCombiner
{
    public ulong Combine(ulong parentKey, ulong childKey) => CombineKeys(parentKey, childKey);

    internal static ulong CombineKeys(ulong parentKey, ulong childKey)
    {
        unchecked
        {
            // Multiplying only the parent key makes the order of the keys matter, and adding one keeps a zero key from
            // combining to zero again.
            var z = ((parentKey + 1) * 0x9E3779B97F4A7C15UL) + childKey;

            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;

            return z ^ (z >> 31);
        }
    }
}
