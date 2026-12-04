namespace HEAL.HeuristicLib.Tests.ExecutionModel;

public class ExecutionConcurrencyTests
{
    // Limit classes: the default, the smallest valid limit, an interior limit and int.MaxValue, which means unbounded.
    [Theory]
    [InlineData(ExecutionConcurrencyKind.Sequential, null, 1)]
    [InlineData(ExecutionConcurrencyKind.Concurrent, null, int.MaxValue)]
    [InlineData(ExecutionConcurrencyKind.Concurrent, 1, 1)]
    [InlineData(ExecutionConcurrencyKind.Concurrent, 3, 3)]
    [InlineData(ExecutionConcurrencyKind.Concurrent, int.MaxValue, int.MaxValue)]
    public void Factories_PreserveSchedulingKindAndLimit(ExecutionConcurrencyKind kind, int? configuredLimit, int expectedLimit)
    {
        var concurrency = kind switch
        {
            ExecutionConcurrencyKind.Sequential => ExecutionConcurrency.Sequential(),
            ExecutionConcurrencyKind.Concurrent when configuredLimit is int limit => ExecutionConcurrency.Concurrent(limit),
            ExecutionConcurrencyKind.Concurrent => ExecutionConcurrency.Concurrent(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        concurrency.Kind.ShouldBe(kind);
        concurrency.MaximumConcurrency.ShouldBe(expectedLimit);
    }

    // Rejected class: zero and below. One is the smallest valid limit.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Concurrent_RequiresPositiveMaximumConcurrency(int maximumConcurrency)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ExecutionConcurrency.Concurrent(maximumConcurrency));
    }
}
