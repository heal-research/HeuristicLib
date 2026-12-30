using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib;

public sealed class RandomProfile
{
    public IKeyCombiner KeyCombiner { get; }

    /// <summary>Creates the engine of one generator from its seed.</summary>
    /// <remarks>
    /// Runs at the generator's first draw, on the thread that draws, and never for a generator that is only forked. The
    /// engine must depend only on the seed. Otherwise the draws depend on the order in which generators are first used.
    /// </remarks>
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
