namespace HEAL.HeuristicLib.Random;

public class RandomNumberGenerator : IRandomNumberGenerator
{
    private readonly ulong key;
    private readonly IKeyCombiner keyCombiner;
    private readonly Func<ulong, IRandomEngine> engineFactory;
    private readonly IRandomEngine engine;

    private RandomNumberGenerator(ulong key, IKeyCombiner keyCombiner, Func<ulong, IRandomEngine> engineFactory)
    {
        this.key = key;
        this.keyCombiner = keyCombiner;
        this.engineFactory = engineFactory;
        engine = engineFactory(key);
    }

    public static IRandomNumberGenerator Create(ulong seed) => Create(seed, RandomProfile.Default);
    public static IRandomNumberGenerator Create(int seed) => Create((ulong)seed, RandomProfile.Default);

    // The key combiner hashes the seed, so that the forks of neighboring seeds do not meet.
    public static IRandomNumberGenerator Create(ulong seed, RandomProfile profile) =>
        new RandomNumberGenerator(profile.KeyCombiner.Combine(0, seed), profile.KeyCombiner, profile.EngineFactory);

    public IRandomNumberGenerator Fork(ulong forkKey)
    {
        var combinedKey = keyCombiner.Combine(key, forkKey);
        return new RandomNumberGenerator(combinedKey, keyCombiner, engineFactory);
    }

    // The top 53 bits select one of the 2^53 equally spaced doubles in [0, 1), each with the same probability.
    public double NextDouble() => (engine.NextUInt64() >> 11) * (1.0 / (1UL << 53));

    public ulong NextUInt64() => engine.NextUInt64();
}
