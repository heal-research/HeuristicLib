using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>A recurring decision. Resolve each independent use in its own child scope.</summary>
public interface ITrigger : IConfigurationNode<ITriggerExecutor>;

public static class Trigger
{
    public static EveryNthIterationTrigger EveryIteration() => new(1);

    /// <summary>Fires on checks n, 2n, 3n and so on. Creating the initial population does not count.</summary>
    public static EveryNthIterationTrigger EveryNthIteration(int interval) => new(interval);

    /// <summary>Compares each reading with the previous one, starting at executor construction.</summary>
    /// <remarks>
    /// A fresh executor cannot detect changes that occurred before its construction, even when it receives
    /// a population from an earlier stage. Share the trigger across sequential stages to retain its last reading.
    /// </remarks>
    public static OnChangeTrigger<T> OnChange<T>(IClock<T> clock) => new(clock);
}

/// <summary>
/// Fires on every n-th check, such as every n-th iteration of an algorithm. Creating the initial population does not
/// count.
/// </summary>
/// <param name="Interval">
/// The number of checks from one firing to the next. The expected value is positive, and validation rejects others.
/// </param>
[Configuration("EveryNthIterationTrigger")]
public sealed record EveryNthIterationTrigger(int Interval) : ITrigger
{
    public static Parameter<EveryNthIterationTrigger, int> IntervalParameter { get; } =
        new(nameof(Interval), static trigger => trigger.Interval, static (trigger, value) => trigger with { Interval = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [IntervalParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public void Validate(ValidationContext context) => context.Require(Interval > 0, IntervalParameter, "must be positive");

    public ITriggerExecutor CreateExecutionNode(ResolutionScope scope) => new Executor(Interval);

    private sealed class Executor(int interval) : ITriggerExecutor
    {
        private int count;

        public bool IsDue()
        {
            if (++count < interval)
                return false;

            count = 0;
            return true;
        }
    }
}

/// <summary>Fires on each check whose clock reading differs from the previous one.</summary>
/// <param name="Clock">The clock to read, such as one of a counter or a duration.</param>
[Configuration("OnChangeTrigger")]
public sealed record OnChangeTrigger<T>(IClock<T> Clock) : ITrigger
{
    public static Parameter<OnChangeTrigger<T>, IClock<T>> ClockParameter { get; } =
        new(nameof(Clock), static trigger => trigger.Clock, static (trigger, value) => trigger with { Clock = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ClockParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public ITriggerExecutor CreateExecutionNode(ResolutionScope scope) => new Executor(scope.Results.Result<IClockReading<T>>(Clock));

    private sealed class Executor(IClockReading<T> clock) : ITriggerExecutor
    {
        private T previous = clock.Read();

        public bool IsDue()
        {
            var current = clock.Read();
            if (EqualityComparer<T>.Default.Equals(previous, current))
                return false;

            previous = current;
            return true;
        }
    }
}
