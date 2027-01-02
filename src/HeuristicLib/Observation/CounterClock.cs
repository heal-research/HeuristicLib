using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>Reads a counter's root accumulator as a clock.</summary>
/// <param name="Counter">The counter to read.</param>
/// <remarks>
/// Reads the root's accumulator whatever <see cref="ResolutionScope.Share"/> narrows in ordinary resolution.
/// This clock places nothing. Two clocks of the same counter are equal.
/// </remarks>
[Configuration("CounterClock")]
public sealed partial record CounterClock(Counter Counter) : IClock<long>
{
    [Parameter]
    public Counter Counter { get; init; } = Counter;

    /// <summary>Creates a reading of this run's root accumulator.</summary>
    public IClockReading<long> CreateExecutionNode(ResolutionScope scope)
    {
        var accumulator = scope.Results.Result(Counter);
        return new Reading(accumulator);
    }

    private sealed class Reading(CountAccumulator accumulator) : IClockReading<long>
    {
        public long Read() => accumulator.CurrentCount;
    }
}
