namespace HEAL.HeuristicLib.Random;

/// <summary>
/// The Philox4x64-10 counter-based engine of Salmon et al. (2011), Parallel Random Numbers: As Easy as 1, 2, 3, the
/// algorithm of Random123 and NumPy's <c>Philox</c>.
/// </summary>
/// <remarks>
/// The seed is the first key word and the second key word is zero. The 256-bit counter starts at zero, and each counter
/// value yields four draws in order before the counter advances.
/// </remarks>
public sealed class PhiloxEngine : IRandomEngine
{
    private const int Rounds = 10;
    private const ulong Multiplier0 = 0xD2E7470EE14C6C93UL;
    private const ulong Multiplier1 = 0xCA5A826395121157UL;
    private const ulong Weyl0 = 0x9E3779B97F4A7C15UL;
    private const ulong Weyl1 = 0xBB67AE8584CAA73BUL;

    private readonly ulong key0;
    private readonly ulong key1;
    private ulong counter0, counter1, counter2, counter3;
    private ulong output0, output1, output2, output3;
    private int position = 4;

    public PhiloxEngine(ulong seed)
        : this(seed, 0, 0, 0, 0, 0)
    {
    }

    // Starts from any key and counter, with the first counter word lowest, to check values a seed cannot reach soon.
    internal PhiloxEngine(ulong key0, ulong key1, ulong counter0, ulong counter1, ulong counter2, ulong counter3)
    {
        this.key0 = key0;
        this.key1 = key1;
        (this.counter0, this.counter1, this.counter2, this.counter3) = (counter0, counter1, counter2, counter3);
    }

    public ulong NextUInt64()
    {
        if (position == 4)
        {
            GenerateBlock();
            position = 0;
        }

        return position++ switch
        {
            0 => output0,
            1 => output1,
            2 => output2,
            _ => output3
        };
    }

    private void GenerateBlock()
    {
        unchecked
        {
            ulong x0 = counter0, x1 = counter1, x2 = counter2, x3 = counter3;
            ulong k0 = key0, k1 = key1;
            for (var round = 0; round < Rounds; round++)
            {
                if (round > 0)
                {
                    k0 += Weyl0;
                    k1 += Weyl1;
                }

                var high0 = Math.BigMul(Multiplier0, x0, out var low0);
                var high1 = Math.BigMul(Multiplier1, x2, out var low1);
                (x0, x1, x2, x3) = (high1 ^ x1 ^ k0, low1, high0 ^ x3 ^ k1, low0);
            }

            (output0, output1, output2, output3) = (x0, x1, x2, x3);

            // The counter is one 256-bit number with the first word lowest.
            if (++counter0 == 0 && ++counter1 == 0 && ++counter2 == 0)
            {
                counter3++;
            }
        }
    }
}
