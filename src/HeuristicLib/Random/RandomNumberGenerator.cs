using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib;

/// <summary>
/// The source of randomness passed to algorithms, operators and problems.
/// </summary>
/// <remarks>
/// The generator offers only the basic draws. Ranged values, other value types, arrays and span fills are extensions
/// that build on <see cref="NextDouble"/>.
/// <para>
/// A call that receives a generator may draw from it and fork it under any key. Code that makes several such calls, for
/// example an algorithm that calls several operators, therefore forks one generator for each call under a key of its own.
/// Two calls with the same generator would repeat each other's forks.
/// </para>
/// <para>
/// Draws change the generator without synchronization, so only one thread at a time may draw from it. Concurrent draws can
/// repeat values. Fork the generator once for each concurrent unit of work instead.
/// </para>
/// </remarks>
public interface IRandomNumberGenerator
{
    /// <summary>Draws a uniformly distributed double from <c>[0, 1)</c>.</summary>
    double NextDouble();

    /// <summary>Draws the next 64 random bits.</summary>
    ulong NextUInt64();

    /// <summary>
    /// Creates a deterministic child generator without drawing from or changing the state of this generator. Concurrent calls on the same generator are supported.
    /// </summary>
    /// <param name="forkKey">Selects the child generator. The same key always gives the same random sequence, however much was drawn from this generator.</param>
    IRandomNumberGenerator Fork(ulong forkKey);
}

public class RandomNumberGenerator : IRandomNumberGenerator
{
    private const double DoubleScale = 1.0 / (1UL << 53);

    private readonly ulong key;
    private readonly RandomProfile profile;

    // Created by the first draw. Many generators are only forked, or go to an operation that draws nothing, such as a
    // deterministic evaluation.
    private IRandomEngine? engine;

    private RandomNumberGenerator(ulong key, RandomProfile profile)
    {
        this.key = key;
        this.profile = profile;
    }

    /// <summary>
    /// A shared generator for calls that must not use randomness. It can be forked, but every draw throws.
    /// </summary>
    public static IRandomNumberGenerator NoRandom { get; } = new NoRandomNumberGenerator();

    public static IRandomNumberGenerator Create(ulong seed)
    {
        return new DefaultRandomNumberGenerator(SplitMix64KeyCombiner.CombineKeys(0, seed));
    }

    public static IRandomNumberGenerator Create(int seed) => Create((ulong)seed);

    // The key combiner hashes the seed, so that the forks of neighboring seeds do not meet.
    public static IRandomNumberGenerator Create(ulong seed, RandomProfile profile)
    {
        return ReferenceEquals(profile, RandomProfile.Default)
            ? new DefaultRandomNumberGenerator(SplitMix64KeyCombiner.CombineKeys(0, seed))
            : new RandomNumberGenerator(profile.KeyCombiner.Combine(0, seed), profile);
    }

    public IRandomNumberGenerator Fork(ulong forkKey)
    {
        var combinedKey = profile.KeyCombiner.Combine(key, forkKey);
        return new RandomNumberGenerator(combinedKey, profile);
    }

    // The top 53 bits select one of the 2^53 equally spaced doubles in [0, 1), each with the same probability.
    public double NextDouble() => (NextUInt64() >> 11) * DoubleScale;

    public ulong NextUInt64() => (engine ?? CreateEngine()).NextUInt64();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private IRandomEngine CreateEngine() => engine = profile.EngineFactory(key);

    // Specialized for RandomProfile.Default (SplitMix64KeyCombiner + Pcg64DxsmEngine): keeps the PCG64-DXSM state
    // inline so a fork that draws allocates one object instead of two and avoids delegate and interface dispatch.
    private sealed class DefaultRandomNumberGenerator(ulong key) : IRandomNumberGenerator
    {
        private readonly ulong key = key;
        private Pcg64DxsmState state = default;

        public IRandomNumberGenerator Fork(ulong forkKey)
        {
            return new DefaultRandomNumberGenerator(SplitMix64KeyCombiner.CombineKeys(key, forkKey));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double NextDouble() => (NextUInt64() >> 11) * DoubleScale;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong NextUInt64()
        {
            if (!state.IsInitialized)
                Pcg64DxsmState.Initialize(ref state, key);

            return state.NextUInt64();
        }
    }

    private sealed class NoRandomNumberGenerator : IRandomNumberGenerator
    {
        public IRandomNumberGenerator Fork(ulong forkKey) => this;

        public double NextDouble()
        {
            throw new InvalidOperationException("No random engine cannot generate values.");
        }

        public ulong NextUInt64()
        {
            throw new InvalidOperationException("No random engine cannot generate values.");
        }
    }
}

public static class RandomNumberGeneratorExtensions
{
    extension(IRandomNumberGenerator rng)
    {
        public IRandomNumberGenerator Fork(int forkKey) => rng.Fork((ulong)forkKey);

        public IRandomNumberGenerator Fork(long forkKey) => rng.Fork((ulong)forkKey);

        /// <summary>Creates the child generator of a named part, such as an operator slot: <c>random.Fork(nameof(Crossover))</c>.</summary>
        /// <remarks>
        /// The same name gives the same random sequence on every runtime and platform. Names are case-sensitive, and
        /// renaming a part changes its sequence.
        /// </remarks>
        public IRandomNumberGenerator Fork(string name) => rng.Fork(HashName(name));
    }

    // 64-bit FNV-1a over the UTF-16 code units. string.GetHashCode differs between processes.
    private static ulong HashName(string name)
    {
        unchecked
        {
            var hash = 0xCBF29CE484222325UL;
            foreach (var character in name)
                hash = (hash ^ character) * 0x100000001B3UL;

            return hash;
        }
    }
}
