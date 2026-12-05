using System.Buffers.Binary;

namespace HEAL.HeuristicLib.Random;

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
