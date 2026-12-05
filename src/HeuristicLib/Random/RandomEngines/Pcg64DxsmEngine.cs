namespace HEAL.HeuristicLib.Random;

/// <summary>
/// A PCG64-DXSM engine: a 128-bit linear congruential state with the DXSM output function, the algorithm of NumPy's
/// <c>PCG64DXSM</c>. Each draw is a full 64-bit output.
/// </summary>
/// <remarks>
/// SplitMix64 expands the seed into the 128-bit initial state and the 128-bit stream selector, which seed the generator
/// as the reference implementation does. From the same internal state the engine produces the same draws as NumPy, but
/// NumPy derives that state from a seed through its own <c>SeedSequence</c>, so the same seed gives different draws.
/// </remarks>
public sealed class Pcg64DxsmEngine : IRandomEngine
{
    private const ulong Multiplier = 0xDA942042E4DD58B5UL;

    private ulong stateHigh;
    private ulong stateLow;
    private readonly ulong incrementHigh;
    private readonly ulong incrementLow;

    public Pcg64DxsmEngine(ulong seed)
    {
        var initialStateHigh = SplitMix64(ref seed);
        var initialStateLow = SplitMix64(ref seed);
        var streamHigh = SplitMix64(ref seed);
        var streamLow = SplitMix64(ref seed);

        // The increment is the stream selector shifted left by one with the lowest bit set, so it is always odd.
        incrementHigh = (streamHigh << 1) | (streamLow >> 63);
        incrementLow = (streamLow << 1) | 1UL;

        Step();
        var low = stateLow + initialStateLow;
        stateHigh += initialStateHigh + (low < stateLow ? 1UL : 0UL);
        stateLow = low;
        Step();
    }

    public ulong NextUInt64()
    {
        // The output is taken from the state before the step.
        var high = stateHigh;
        high ^= high >> 32;
        high = unchecked(high * Multiplier);
        high ^= high >> 48;
        high = unchecked(high * (stateLow | 1UL));

        Step();
        return high;
    }

    // state = state * multiplier + increment, modulo 2^128
    private void Step()
    {
        unchecked
        {
            var productHigh = Math.BigMul(stateLow, Multiplier, out var productLow) + stateHigh * Multiplier;
            var low = productLow + incrementLow;
            stateHigh = productHigh + incrementHigh + (low < productLow ? 1UL : 0UL);
            stateLow = low;
        }
    }

    private static ulong SplitMix64(ref ulong state)
    {
        unchecked
        {
            var z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
