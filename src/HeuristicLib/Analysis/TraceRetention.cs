using System.Collections;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib;

/// <summary>
/// Decides which computed values a trace retains.
/// </summary>
/// <remarks>
/// Derive from this record for a retention of your own. A retention is an immutable policy, and equal settings make equal
/// retentions. What it counts or remembers belongs to the <see cref="RetentionDecider{TValue}"/>
/// it creates for each trace, so traces sharing one retention, and the runs of one trace analyzer, decide
/// independently. The value function runs before retention, including for skipped values. A best-so-far curve
/// applies retention to the running best candidate, rather than to the whole point.
/// </remarks>
public abstract record TraceRetention : IConfigurationNode
{
    public static TraceRetention EveryObservation() => new EveryObservationRetention();
    /// <summary>Retains values at observations n, 2n, 3n, and so on, without extra initial or final entries.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
    public static TraceRetention EveryNth(int interval) => new EveryNthRetention(interval);
    /// <summary>Retains the first value and subsequent changes under the given equality.</summary>
    /// <param name="equality">Compares values; <see langword="null"/> uses the value type's default equality.</param>
    public static TraceRetention OnChange(IEqualityComparer? equality = null) => new OnChangeRetention { Equality = equality };
    /// <summary>Retains only the most recent value and its own clock readings.</summary>
    public static TraceRetention LatestOnly() => new LatestOnlyRetention();

    /// <summary>The settings of this retention. A document stores nothing else, so list all of them.</summary>
    public virtual IReadOnlyList<IParameter> GetParameters() => [];

    /// <summary>Creates the decider of one trace, which keeps whatever progress the retention needs.</summary>
    public abstract RetentionDecider<TValue> CreateDecider<TValue>();
}

/// <summary>Appends every computed value without keeping retention progress.</summary>
[Configuration("EveryObservationRetention")]
public sealed record EveryObservationRetention : TraceRetention
{
    public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>();

    private sealed class Decider<TValue> : RetentionDecider<TValue>
    {
        public override RetentionDecision Decide(TValue value) => RetentionDecision.Append;
    }
}

/// <summary>Records observations n, 2n, 3n, and so on. No extra initial or final entry is added.</summary>
[Configuration("EveryNthRetention")]
public sealed record EveryNthRetention : TraceRetention
{
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
    public EveryNthRetention(int interval)
    {
        Interval = interval;
    }

    /// <summary>How many observations it takes until the next one is kept. The value must be positive.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int Interval
    {
        get;
        init
        {
            // A result is also created without a validation of the graph, and a decider cannot count in steps of zero.
#pragma warning disable S3236 // the exception names the property, not the value keyword
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, nameof(Interval));
#pragma warning restore S3236
            field = value;
        }
    }

    public static Parameter<EveryNthRetention, int> IntervalParameter { get; } =
        new(nameof(Interval), static retention => retention.Interval, static (retention, value) => retention with { Interval = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [IntervalParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>(Interval);

    private sealed class Decider<TValue>(int interval) : RetentionDecider<TValue>
    {
        private long observed;

        public override RetentionDecision Decide(TValue value) =>
            ++observed % interval == 0 ? RetentionDecision.Append : RetentionDecision.Skip;
    }
}

/// <summary>
/// Records the first value and subsequent changes.
/// </summary>
/// <remarks>
/// Sameness is decided by <see cref="EqualityComparer{T}.Default"/> unless <see cref="Equality"/> holds a comparer.
/// That comparer is untyped because the retention serves traces of every value type.
/// </remarks>
[Configuration("OnChangeRetention")]
public sealed record OnChangeRetention : TraceRetention
{
    /// <summary>Decides which observed values count as the same. Null uses the value type's default equality. A document cannot store it.</summary>
    public IEqualityComparer? Equality { get; init; }

    public static Parameter<OnChangeRetention, IEqualityComparer?> EqualityParameter { get; } =
        new(nameof(Equality), static retention => retention.Equality, static (retention, value) => retention with { Equality = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [EqualityParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>(Equality);

    private sealed class Decider<TValue>(IEqualityComparer? equality) : RetentionDecider<TValue>
    {
        private bool hasPrevious;
        private TValue? previous;

        public override RetentionDecision Decide(TValue value)
        {
            if (hasPrevious && AreSame(previous!, value))
                return RetentionDecision.Skip;
            previous = value;
            hasPrevious = true;
            return RetentionDecision.Append;
        }

        private bool AreSame(TValue left, TValue right) =>
            equality is null ? EqualityComparer<TValue>.Default.Equals(left, right) : equality.Equals(left, right);
    }
}

/// <summary>
/// Keeps one entry, the most recent, with the moment of its own observation. Earlier values are not history the
/// trace ever held, so a trace retaining this way answers what it reads now rather than how that moved.
/// </summary>
[Configuration("LatestOnlyRetention")]
public sealed record LatestOnlyRetention : TraceRetention
{
    public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>();

    private sealed class Decider<TValue> : RetentionDecider<TValue>
    {
        public override RetentionDecision Decide(TValue value) => RetentionDecision.ReplaceLatest;
    }
}
