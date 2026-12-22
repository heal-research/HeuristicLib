using System.Buffers.Binary;

namespace HEAL.HeuristicLib.Random;

/// <summary>An engine that draws its bits as bytes from a seeded <see cref="System.Random"/>.</summary>
/// <remarks>
/// <see cref="System.Random"/> takes a 32-bit seed and treats a seed and its negation alike. The engine passes the low 32
/// bits of its seed, so seeds and fork keys that agree there, or differ only in sign, give the same stream.
/// </remarks>
public sealed class SystemRandomEngine : IRandomEngine
{
    private readonly System.Random random;

    public SystemRandomEngine(ulong seed)
    {
#pragma warning disable S2245 // a seed has to reproduce its stream
        random = new System.Random(unchecked((int)seed));
#pragma warning restore S2245
    }

    public ulong NextUInt64()
    {
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        random.NextBytes(bytes);
        return BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }
}
