using System.Runtime.CompilerServices;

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
    private Pcg64DxsmState state;

    public Pcg64DxsmEngine(ulong seed)
    {
        state = default;
        Pcg64DxsmState.Initialize(ref state, seed);
    }

    public ulong NextUInt64() => state.NextUInt64();
}

// Inline PCG64-DXSM state shared by Pcg64DxsmEngine and RandomNumberGenerator's default-profile path.
internal struct Pcg64DxsmState
{
    private const ulong Multiplier = 0xDA942042E4DD58B5UL;

    private ulong stateHigh;
    private ulong stateLow;
    private ulong incrementHigh;
    // PCG64-DXSM increments are always odd once initialized, so zero uniquely marks an uninitialized state.
    private ulong incrementLow;

    internal readonly bool IsInitialized => incrementLow != 0;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Initialize(ref Pcg64DxsmState state, ulong seed)
    {
        var initialStateHigh = SplitMix64(ref seed);
        var initialStateLow = SplitMix64(ref seed);
        var streamHigh = SplitMix64(ref seed);
        var streamLow = SplitMix64(ref seed);

        // The increment is the stream selector shifted left by one with the lowest bit set, so it is always odd.
        state.incrementHigh = (streamHigh << 1) | (streamLow >> 63);
        state.incrementLow = (streamLow << 1) | 1UL;

        state.Step();
        var low = state.stateLow + initialStateLow;
        state.stateHigh += initialStateHigh + (low < state.stateLow ? 1UL : 0UL);
        state.stateLow = low;
        state.Step();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ulong NextUInt64()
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
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Step()
    {
        unchecked
        {
            var productHigh = Math.BigMul(stateLow, Multiplier, out var productLow) + (stateHigh * Multiplier);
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
