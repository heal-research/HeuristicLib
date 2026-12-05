namespace HEAL.HeuristicLib.Random;

/// <summary>A PCG32 engine with a 64-bit state; each 64-bit draw combines two 32-bit outputs.</summary>
/// <remarks>
/// Each 32-bit output is equidistributed over the period of 2^64 steps, but the 64-bit state cannot produce every pair
/// of outputs, so a 64-bit draw does not reach every 64-bit value.
/// </remarks>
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
