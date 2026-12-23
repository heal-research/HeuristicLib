using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib.Worker;

/// <summary>Keeps every early observation and ever fewer later ones, so that a long run does not fill the memory.</summary>
/// <remarks>
/// The distance between two kept observations grows to a thousandth of the observations so far. A curve therefore keeps its
/// shape, and a run with a billion iterations has about 15,000 rows.
/// </remarks>
internal sealed class ThinningRetention : TraceRetention
{
    private const int Resolution = 1000;

    public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>();

    private sealed class Decider<TValue> : RetentionDecider<TValue>
    {
        private long observed;
        private long next = 1;

        public override RetentionDecision Decide(TValue value)
        {
            if (++observed < next)
                return RetentionDecision.Skip;
            next = observed + Math.Max(1, observed / Resolution);
            return RetentionDecision.Append;
        }
    }
}
