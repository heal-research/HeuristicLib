using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer's retention that keeps the first values only.</summary>
[Configuration("Consumer.FirstValuesRetention")]
public sealed record FirstValuesRetention(int Count) : TraceRetention
{
    public static Parameter<FirstValuesRetention, int> CountParameter { get; } =
        new(nameof(Count), static retention => retention.Count, static (retention, value) => retention with { Count = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [CountParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>(Count);

    private sealed class Decider<TValue>(int count) : RetentionDecider<TValue>
    {
        private int retained;

        public override RetentionDecision Decide(TValue value) => ++retained <= count ? RetentionDecision.Append : RetentionDecision.Skip;
    }
}
