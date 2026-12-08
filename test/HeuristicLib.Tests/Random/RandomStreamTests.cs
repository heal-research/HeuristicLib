namespace HEAL.HeuristicLib.Tests.Random;

public sealed class RandomStreamTests
{
    private const int KeyCount = 32;

    public static TheoryData<string> Profiles => ["Default", "Philox", "System", "Simple"];

    // Covers neighboring seeds one fork apart, Create(s).Fork(t + 1) and Create(s + 1).Fork(t), and a swapped seed and
    // fork key, Create(a).Fork(b) and Create(b).Fork(a).
    [Theory]
    [MemberData(nameof(Profiles))]
    public void SeedsAndTheirForks_HaveSeparateStreams(string profile)
    {
        var roots = Enumerable.Range(0, KeyCount).Select(seed => RandomNumberGenerator.Create((ulong)seed, Profile(profile))).ToArray();

        ShouldHaveSeparateStreams([.. roots, .. roots.SelectMany(Forks)]);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void NestedForks_HaveSeparateStreams(string profile)
    {
        var root = RandomNumberGenerator.Create(0UL, Profile(profile));
        var forks = Forks(root).ToArray();

        ShouldHaveSeparateStreams([root, .. forks, .. forks.SelectMany(Forks)]);
    }

    // The largest key is also the key of seed -1.
    [Theory]
    [MemberData(nameof(Profiles))]
    public void TheLargestSeedAndForkKey_HaveSeparateStreams(string profile)
    {
        var root = RandomNumberGenerator.Create(ulong.MaxValue, Profile(profile));
        var fork = root.Fork(ulong.MaxValue);

        ShouldHaveSeparateStreams([root, fork, fork.Fork(ulong.MaxValue)]);
    }

    private static IEnumerable<IRandomNumberGenerator> Forks(IRandomNumberGenerator random) =>
        Enumerable.Range(0, KeyCount).Select(random.Fork);

    private static void ShouldHaveSeparateStreams(IReadOnlyList<IRandomNumberGenerator> generators) =>
        generators.Select(random => random.NextUInt64()).Distinct().Count().ShouldBe(generators.Count);

    private static RandomProfile Profile(string name) => name switch
    {
        "Default" => RandomProfile.Default,
        "Philox" => RandomProfile.Philox,
        "System" => RandomProfile.System,
        "Simple" => new RandomProfile(new SimpleKeyCombiner(), seed => new Pcg64DxsmEngine(seed)),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };
}
