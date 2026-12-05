using System.Buffers.Binary;

namespace HEAL.HeuristicLib.Random;

/// <summary>An engine that draws its bits as bytes from a seeded <see cref="System.Random"/>.</summary>
public sealed class SystemRandomEngine : IRandomEngine
{
    private readonly System.Random random;

    public SystemRandomEngine(ulong seed)
    {
        random = new System.Random(unchecked((int)seed));
    }

    public ulong NextUInt64()
    {
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        random.NextBytes(bytes);
        return BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }
}
