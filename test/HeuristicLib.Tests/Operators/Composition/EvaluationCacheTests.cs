namespace HEAL.HeuristicLib.Tests.Composition.Operators;

public sealed class EvaluationCacheTests
{
    // Size limits: none keeps every entry, zero keeps nothing, and one and two keep that many of the latest entries.
    [Theory]
    [InlineData(null, 10)]
    [InlineData(0L, 0)]
    [InlineData(1L, 1)]
    [InlineData(2L, 2)]
    public void Set_KeepsTheLatestEntriesUpToTheLimitAlsoAfterClear(long? sizeLimit, int kept)
    {
        var cache = new EvaluationCache<int>(sizeLimit);

        SetAll(cache, Enumerable.Range(0, 10));
        KeysIn(cache, Enumerable.Range(0, 10)).ShouldBe(Enumerable.Range(10 - kept, kept));

        cache.Clear();
        KeysIn(cache, Enumerable.Range(0, 10)).ShouldBeEmpty();

        SetAll(cache, Enumerable.Range(0, 10));
        KeysIn(cache, Enumerable.Range(0, 10)).ShouldBe(Enumerable.Range(10 - kept, kept));
    }

    [Fact]
    public void TryGet_CountsAHitAsAUse()
    {
        var cache = new EvaluationCache<int>(sizeLimit: 2);
        SetAll(cache, [1, 2]);
        cache.TryGet(1, out _).ShouldBeTrue();

        SetAll(cache, [3]);

        KeysIn(cache, [1, 2, 3]).ShouldBe([1, 3]);
    }

    [Fact]
    public void Set_OfAnExistingKeyReplacesItsValueAndCountsAsAUse()
    {
        var cache = new EvaluationCache<int>(sizeLimit: 2);
        SetAll(cache, [1, 2]);

        cache.Set(1, new ObjectiveVector(10));
        // Nothing was replaced. The lookups leave 1 as the least recently used entry again.
        KeysIn(cache, [1, 2]).ShouldBe([1, 2]);

        cache.Set(1, new ObjectiveVector(20));
        SetAll(cache, [3]);
        KeysIn(cache, [1, 2, 3]).ShouldBe([1, 3]);
        cache.TryGet(1, out var value).ShouldBeTrue();
        value.ShouldBe(new ObjectiveVector(20));
    }

    [Fact]
    public async Task ConcurrentUse_KeepsValuesWithTheirKeysAndNeverExceedsTheLimit()
    {
        const int limit = 8;
        var cache = new EvaluationCache<int>(limit);
        using var start = new Barrier(4);

        var mismatches = await Task.WhenAll(Enumerable.Range(0, 4).Select(worker => Task.Factory.StartNew(() =>
        {
            var random = RandomNumberGenerator.Create(worker);
            var wrong = 0;
            start.SignalAndWait();
            for (var i = 0; i < 20_000; i++)
            {
                var key = random.NextInt(3 * limit);
                if (!cache.TryGet(key, out var value))
                    cache.Set(key, new ObjectiveVector(key));
                else if (!value.Equals(new ObjectiveVector(key)))
                    wrong++;
                if (i % 1_000 == 0)
                    cache.Clear();
            }
            return wrong;
        }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

        mismatches.ShouldAllBe(count => count == 0);
        KeysIn(cache, Enumerable.Range(0, 3 * limit)).Count().ShouldBeLessThanOrEqualTo(limit);
        // Entries and their order still agree: new entries replace exactly the old ones.
        SetAll(cache, Enumerable.Range(100, limit));
        KeysIn(cache, Enumerable.Range(0, 100 + limit)).ShouldBe(Enumerable.Range(100, limit));
    }

    [Fact]
    public async Task ConcurrentUse_WithoutALimitKeepsEveryEntry()
    {
        const int keys = 20_000;
        var cache = new EvaluationCache<int>();
        using var start = new Barrier(4);

        // Two workers set the even keys and two the odd ones, so that both new and existing keys are set concurrently.
        await Task.WhenAll(Enumerable.Range(0, 4).Select(worker => Task.Factory.StartNew(() =>
        {
            start.SignalAndWait();
            for (var key = worker % 2; key < keys; key += 2)
                cache.Set(key, new ObjectiveVector(key));
        }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

        Enumerable.Range(0, keys)
            .Count(key => cache.TryGet(key, out var value) && value.Equals(new ObjectiveVector(key)))
            .ShouldBe(keys);
    }

    [Fact]
    public void SetBatch_RespectsSizeLimitAndReplacesExistingKeys()
    {
        var cache = new EvaluationCache<int>(sizeLimit: 3);
        ObjectiveVector[] values = [new(1), new(2), new(3), new(20), new(4)];

        cache.SetBatch([1, 2, 3, 2, 4], values);

        KeysIn(cache, [1, 2, 3, 4]).ShouldBe([2, 3, 4]);
        cache.TryGet(2, out var updated).ShouldBeTrue();
        updated.ShouldBe(new ObjectiveVector(20));
    }

    private static void SetAll(EvaluationCache<int> cache, IEnumerable<int> keys)
    {
        foreach (var key in keys)
            cache.Set(key, new ObjectiveVector(key));
    }

    // Looks the keys up in order, so each one found becomes the most recently used.
    private static int[] KeysIn(EvaluationCache<int> cache, IEnumerable<int> keys) =>
        keys.Where(key => cache.TryGet(key, out _)).ToArray();
}
