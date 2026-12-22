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
