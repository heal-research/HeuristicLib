using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib;

public class RandomNumberGenerator : IRandomNumberGenerator
{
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
    public static IRandomNumberGenerator NoRandom { get; } =
        Create(0, new RandomProfile(new SimpleKeyCombiner(), static _ => new NoRandomEngine()));

    public static IRandomNumberGenerator Create(ulong seed) => Create(seed, RandomProfile.Default);
    public static IRandomNumberGenerator Create(int seed) => Create((ulong)seed, RandomProfile.Default);

    // The key combiner hashes the seed, so that the forks of neighboring seeds do not meet.
    public static IRandomNumberGenerator Create(ulong seed, RandomProfile profile) =>
        new RandomNumberGenerator(profile.KeyCombiner.Combine(0, seed), profile);

    public IRandomNumberGenerator Fork(ulong forkKey)
    {
        var combinedKey = profile.KeyCombiner.Combine(key, forkKey);
        return new RandomNumberGenerator(combinedKey, profile);
    }

    // The top 53 bits select one of the 2^53 equally spaced doubles in [0, 1), each with the same probability.
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    public ulong NextUInt64() => (engine ??= profile.EngineFactory(key)).NextUInt64();
}
