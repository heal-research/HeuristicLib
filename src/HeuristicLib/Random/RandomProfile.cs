namespace HEAL.HeuristicLib.Random;

public sealed class RandomProfile
{
    public IKeyCombiner KeyCombiner { get; }
    public Func<ulong, IRandomEngine> EngineFactory { get; }

    public RandomProfile(IKeyCombiner keyCombiner, Func<ulong, IRandomEngine> engineFactory)
    {
        KeyCombiner = keyCombiner;
        EngineFactory = engineFactory;
    }

    public static RandomProfile Default { get; } = new(new SplitMix64KeyCombiner(), seed => new Pcg64DxsmEngine(seed));
    public static RandomProfile System { get; } = new(new SplitMix64KeyCombiner(), seed => new SystemRandomEngine(seed));

    public static RandomProfile Philox { get; } = new(new Fmix64KeyCombiner(), seed => new PhiloxEngine(seed));
}
