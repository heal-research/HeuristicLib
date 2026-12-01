namespace HEAL.HeuristicLib.Tests.ExecutionModel;

public class ExecutionConcurrencyTests
{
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
            ExecutionConcurrencyKind.Concurrent when configuredLimit is { } limit => ExecutionConcurrency.Concurrent(limit),
            ExecutionConcurrencyKind.Concurrent => ExecutionConcurrency.Concurrent(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        concurrency.Kind.ShouldBe(kind);
        concurrency.MaximumConcurrency.ShouldBe(expectedLimit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Concurrent_RequiresPositiveMaximumConcurrency(int maximumConcurrency)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ExecutionConcurrency.Concurrent(maximumConcurrency));
    }
}
