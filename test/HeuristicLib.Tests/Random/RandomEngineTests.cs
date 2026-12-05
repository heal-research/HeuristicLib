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
        { 0x243F6A8885A308D3UL, [0xC83B5FB6F07BA696UL, 0xB5C331DB88B72B23UL, 0x3251EEEB78FDD747UL] }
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

    [Fact]
    public void Default_UsesThePcg64DxsmEngine()
    {
        var random = RandomNumberGenerator.Create(7);
        var engine = new Pcg64DxsmEngine(7);

        Draws(random, 4).ShouldBe(Enumerable.Range(0, 4).Select(_ => engine.NextUInt64()));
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

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NextDouble_StaysInTheUnitInterval(string profile)
    {
        var random = RandomNumberGenerator.Create(5, Profile(profile));

        for (var i = 0; i < 1000; i++)
        {
            random.NextDouble().ShouldBeInRange(0.0, Boundaries.JustBelowOne);
        }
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
