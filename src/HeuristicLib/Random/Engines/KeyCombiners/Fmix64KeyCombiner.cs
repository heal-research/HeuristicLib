namespace HEAL.HeuristicLib.Random;

public class Fmix64KeyCombiner : IKeyCombiner
{
    public ulong Combine(ulong parentKey, ulong childKey)
    {
        unchecked
        {
            // Multiplying only the parent key makes the order of the keys matter, and adding one keeps a zero key from
            // combining to zero again.
            var x = ((parentKey + 1) * 0x9E3779B97F4A7C15UL) + childKey;

            x ^= x >> 33;
            x *= 0xFF51AFD7ED558CCDUL;
            x ^= x >> 33;
            x *= 0xC4CEB9FE1A85EC53UL;
            x ^= x >> 33;

            return x;
        }
    }
}
