namespace HEAL.HeuristicLib.Random;

public static class NoRandomExtensions
{
    private static readonly IRandomNumberGenerator NoRandomGenerator =
        RandomNumberGenerator.Create(0, new RandomProfile(new SimpleKeyCombiner(), static _ => new NoRandomEngine()));

    extension(RandomNumberGenerator)
    {
        /// <summary>
        /// A shared generator for calls that must not use randomness. It can be forked, but every draw throws.
        /// </summary>
        public static IRandomNumberGenerator NoRandom => NoRandomGenerator;
    }
}
