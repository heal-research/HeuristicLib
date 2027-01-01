using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>Reads a duration's root accumulator as a clock.</summary>
/// <param name="Duration">The duration to read.</param>
/// <remarks>
/// Reads the root's accumulator whatever <see cref="ResolutionScope.Share"/> narrows in ordinary resolution.
/// This clock places nothing. Two clocks of the same duration are equal.
/// </remarks>
[Configuration("DurationClock")]
public sealed partial record DurationClock(Duration Duration) : IClock<TimeSpan>
{
    [Parameter]
    public Duration Duration { get; init; } = Duration;

    /// <summary>Creates a reading of this run's root accumulator.</summary>
    public IClockReading<TimeSpan> CreateExecutionNode(ResolutionScope scope)
    {
        var accumulator = scope.Results.Result(Duration);
        return new Reading(accumulator);
    }

    private sealed class Reading(DurationAccumulator accumulator) : IClockReading<TimeSpan>
    {
        public TimeSpan Read() => accumulator.CurrentDuration;
    }
}
