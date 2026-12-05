namespace HEAL.HeuristicLib.Random;

public sealed class Pcg32Engine : IRandomEngine
{
    private ulong state;
    private const ulong Multiplier = 6364136223846793005UL;
    private const ulong Increment = 0xDA3E39CB94B95BDBUL; // must be odd (it is)

    public Pcg32Engine(ulong seed)
    {
        state = seed + 0x853C49E6748FEA9BUL;
        NextUInt32(); // warm up
    }

    private uint NextUInt32()
    {
        ulong old = state;
        state = unchecked(old * Multiplier + Increment);

        uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
        int rot = (int)(old >> 59);
        return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
    }

    // Two 32-bit outputs, the first in the high half.
    public ulong NextUInt64()
    {
        ulong high = NextUInt32();
        return (high << 32) | NextUInt32();
    }
}
