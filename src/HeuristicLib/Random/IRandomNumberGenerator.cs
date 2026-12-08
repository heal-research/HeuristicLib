namespace HEAL.HeuristicLib.Random;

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

public static class RandomNumberGeneratorExtensions
{
    extension(IRandomNumberGenerator rng)
    {
        public IRandomNumberGenerator Fork(int forkKey) => rng.Fork((ulong)forkKey);

        public IRandomNumberGenerator Fork(long forkKey) => rng.Fork((ulong)forkKey);
    }
}
