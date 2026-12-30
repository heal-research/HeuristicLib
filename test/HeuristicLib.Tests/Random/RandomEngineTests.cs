using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Random;

public sealed class RandomEngineTests
{
    public static TheoryData<string> Profiles => ["Default", "Pcg32", "Philox", "System"];

    // Draws from NumPy's PCG64DXSM after setting the state that this seeding produces.
    public static TheoryData<ulong, ulong[]> Pcg64DxsmDraws => new()
    {
        { 0UL, [0xA0B6259B0B187D87UL, 0xA63DB0CAF23586E4UL, 0x96152EFDFD76696AUL] },
        { 1UL, [0x9C0CDF2CBEE849EAUL, 0x89FDFCF8C26EDBD0UL, 0x3FE5E6D3C39AE385UL] },
        { 0x243F6A8885A308D3UL, [0xC83B5FB6F07BA696UL, 0xB5C331DB88B72B23UL, 0x3251EEEB78FDD747UL] },
        { ulong.MaxValue, [0xE523367B88AD6EC4UL, 0x61C25B2ED3BD50C2UL, 0xCD36702EC4C5F6AAUL] }
    };

    // Draws from NumPy's Philox with key [seed, 0] and counter zero. The first four for seed 0 are the published
    // Random123 known-answer vector, and the last two come from the next counter value.
    public static TheoryData<ulong, ulong[]> PhiloxDraws => new()
    {
        {
            0UL,
            [0x16554D9ECA36314CUL, 0xDB20FE9D672D0FDCUL, 0xD7E772CEE186176BUL, 0x7E68B68AEC7BA23BUL, 0x02F4BA6408E4D89BUL, 0x3DD62B0B9CA8C5B2UL]
        },
        {
            0x243F6A8885A308D3UL,
            [0x5B2DEA3FCAE9DBB3UL, 0xFE064AB42FCD93A6UL, 0x42385F2E32A07743UL, 0xD64E730B51BEF356UL, 0x4ADA7B8A419B39F6UL, 0x7ABCCB565A3C292DUL]
        },
        {
            ulong.MaxValue,
            [0xFBBC0FD705763D7DUL, 0x5941EC5DAC2BD286UL, 0x7E844D9ABA8C946CUL, 0xEB11E7C2ACB3D49FUL, 0x3C2521C58DDE5BFBUL, 0xB7A1AD5DAE1306D7UL]
        }
    };

    // Draws from NumPy's Philox started at a counter just below a carry. Each case reads two counter values, so the
    // second block follows the carry into the next counter word, or wraps the counter to zero. The first four draws of
    // the all-ones case are the published Random123 known-answer vector for that key and counter.
    public static TheoryData<ulong[], ulong[]> PhiloxCarryDraws => new()
    {
        {
            [ulong.MaxValue, ulong.MaxValue, ulong.MaxValue, ulong.MaxValue, ulong.MaxValue, ulong.MaxValue],
            [0x87B092C3013FE90BUL, 0x438C3C67BE8D0224UL, 0x9CC7D7C69CD777B6UL, 0xA09CAEBF594F0BA0UL,
                0x44B7493D1ACFC229UL, 0x6636AF8E997921DDUL, 0x3F73E132B5B3780EUL, 0x605644DDE03B01B1UL]
        },
        {
            [7UL, 9UL, ulong.MaxValue, ulong.MaxValue, ulong.MaxValue, 0UL],
            [0xE5BBF2DC287D978DUL, 0x45007BE8ABB72DBDUL, 0xB60C99D7B8493966UL, 0x953328B6F0C2F00FUL,
                0x86CF3416D31E9F2BUL, 0xE061DEF3F4E17E97UL, 0x9E9C4872094549D5UL, 0x42F52A9D992D22CAUL]
        },
        {
            [7UL, 9UL, ulong.MaxValue, 0UL, 0UL, 0UL],
            [0x3990530047341EFEUL, 0xAF5EFC2CB203B2C3UL, 0xF2209B189A8704D3UL, 0x5C2601C805D500ABUL,
                0x829610FAA524CCCEUL, 0x2CB702CAD1534DECUL, 0x7E10086DAE2C5E15UL, 0x0D3388884EBF97CBUL]
        }
    };

    [Theory]
    [MemberData(nameof(Pcg64DxsmDraws))]
    public void Pcg64DxsmEngine_MatchesTheReferenceDraws(ulong seed, ulong[] expected)
    {
        var engine = new Pcg64DxsmEngine(seed);

        expected.Select(_ => engine.NextUInt64()).ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(PhiloxDraws))]
    public void PhiloxEngine_MatchesTheReferenceDraws(ulong seed, ulong[] expected)
    {
        var engine = new PhiloxEngine(seed);

        expected.Select(_ => engine.NextUInt64()).ShouldBe(expected);
    }

    // state: key words, then counter words with the first lowest
    [Theory]
    [MemberData(nameof(PhiloxCarryDraws))]
    public void PhiloxEngine_CarriesTheCounterIntoEveryWord(ulong[] state, ulong[] expected)
    {
        var engine = new PhiloxEngine(state[0], state[1], state[2], state[3], state[4], state[5]);

        expected.Select(_ => engine.NextUInt64()).ShouldBe(expected);
    }

    [Fact]
    public void Default_UsesThePcg64DxsmEngine()
    {
        var random = RandomNumberGenerator.Create(7);
        var engine = new Pcg64DxsmEngine(new SplitMix64KeyCombiner().Combine(0, 7));

        Draws(random, 4).ShouldBe(Enumerable.Range(0, 4).Select(_ => engine.NextUInt64()));
    }

    [Fact]
    public void Default_MatchesExplicitPcg64DxsmProfileAcrossForks()
    {
        var customDefault = new RandomProfile(new SplitMix64KeyCombiner(), static seed => new Pcg64DxsmEngine(seed));
        var fast = RandomNumberGenerator.Create(42);
        var generic = RandomNumberGenerator.Create(42UL, customDefault);

        Draws(fast, 8).ShouldBe(Draws(generic, 8));
        Draws(fast.Fork("Crossover").Fork(3), 8).ShouldBe(Draws(generic.Fork("Crossover").Fork(3), 8));
        fast.Fork(99).NextDouble().ShouldBe(generic.Fork(99).NextDouble());
    }

    // Batches fork a generator for every item, also for operations that draw nothing.
    [Fact]
    public void Engine_IsCreatedByTheFirstDrawOnly()
    {
        var seeds = new List<ulong>();
        var random = RandomNumberGenerator.Create(0, new RandomProfile(new SimpleKeyCombiner(), seed =>
        {
            seeds.Add(seed);
            return new Pcg64DxsmEngine(seed);
        }));

        var fork = random.Fork(1UL).Fork(2UL);
        seeds.ShouldBeEmpty();

        var expected = new Pcg64DxsmEngine(new SimpleKeyCombiner().Combine(new SimpleKeyCombiner().Combine(new SimpleKeyCombiner().Combine(0, 0), 1), 2));
        Draws(fork, 4).ShouldBe(Enumerable.Range(0, 4).Select(_ => expected.NextUInt64()));
        seeds.Count.ShouldBe(1);
    }

    // bits: the top 53 give k / 2^53 and the low 11 are ignored, so 0x800 is the first draw above zero
    [Theory]
    [InlineData(0UL, 0.0)]
    [InlineData(0x7FFUL, 0.0)]
    [InlineData(0x800UL, 1.0 / (1UL << 53))]
    [InlineData(1UL << 63, 0.5)]
    [InlineData(ulong.MaxValue, Boundaries.JustBelowOne)]
    public void NextDouble_UsesTheTop53BitsOfOneEngineDraw(ulong bits, double expected)
    {
        var random = RandomNumberGenerator.Create(0, FixedProfile(bits));

        random.NextDouble().ShouldBe(expected);
    }

    [Fact]
    public void NextUInt64_ReturnsTheEngineBits()
    {
        var random = RandomNumberGenerator.Create(0, FixedProfile(0x0123_4567_89AB_CDEFUL, ulong.MaxValue));

        random.NextUInt64().ShouldBe(0x0123_4567_89AB_CDEFUL);
        random.NextUInt64().ShouldBe(ulong.MaxValue);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NextUInt64_ReturnsTheSameBitsForTheSameSeed(string profile)
    {
        var first = Draws(RandomNumberGenerator.Create(5, Profile(profile)), 16);
        var second = Draws(RandomNumberGenerator.Create(5, Profile(profile)), 16);

        second.ShouldBe(first);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NextUInt64_VariesEveryBit(string profile)
    {
        var draws = Draws(RandomNumberGenerator.Create(5, Profile(profile)), 256);

        draws.Aggregate(0UL, (bits, draw) => bits | draw).ShouldBe(ulong.MaxValue);
        draws.Aggregate(ulong.MaxValue, (bits, draw) => bits & draw).ShouldBe(0UL);
    }

    private static ulong[] Draws(IRandomNumberGenerator random, int count) =>
        Enumerable.Range(0, count).Select(_ => random.NextUInt64()).ToArray();

    private static RandomProfile Profile(string name) => name switch
    {
        "Default" => RandomProfile.Default,
        "Pcg32" => new RandomProfile(new SplitMix64KeyCombiner(), seed => new Pcg32Engine(seed)),
        "Philox" => RandomProfile.Philox,
        "System" => RandomProfile.System,
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static RandomProfile FixedProfile(params ulong[] bits) =>
        new(new SimpleKeyCombiner(), _ => new FixedEngine(bits));

    private sealed class FixedEngine(ulong[] bits) : IRandomEngine
    {
        private int index;

        public ulong NextUInt64() => bits[index++];
    }
}
