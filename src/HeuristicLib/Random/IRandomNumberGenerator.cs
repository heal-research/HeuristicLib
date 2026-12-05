namespace HEAL.HeuristicLib.Random;

/// <summary>
/// The source of randomness passed to algorithms, operators and problems.
/// </summary>
/// <remarks>
/// The generator offers only the basic draws. Ranged values, other value types, arrays and span fills are extensions
/// that build on <see cref="NextDouble"/>.
/// </remarks>
public interface IRandomNumberGenerator
{
    /// <summary>Draws a uniformly distributed double from <c>[0, 1)</c>.</summary>
    double NextDouble();

    /// <summary>Draws 64 uniformly distributed random bits.</summary>
    ulong NextUInt64();

    /// <summary>
    /// Creates a deterministic child generator without drawing from or changing the state of this generator. Concurrent calls on the same generator are supported.
    /// </summary>
    IRandomNumberGenerator Fork(ulong forkKey);
}

public static class RandomNumberGeneratorExtensions
{
    extension(IRandomNumberGenerator rng)
    {
        public IRandomNumberGenerator Fork(int forkKey) => rng.Fork((ulong)forkKey);

        public IRandomNumberGenerator Fork(long forkKey) => rng.Fork((ulong)forkKey);
    }
}
