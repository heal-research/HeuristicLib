using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer's analyzer of an algorithm that can be saved with it: the number of states and the time of the last one.</summary>
/// <remarks>The parameters list what creates the result. The wrapper that holds the placed analyzer says which algorithm it observes.</remarks>
[Configuration("Consumer.StateCountAnalyzer")]
public sealed class StateCountAnalyzer<TCandidate, TSearchState> : Analyzer<StateCount>, IObservationReceiver<AlgorithmObservation<TCandidate, TSearchState>>
    where TSearchState : class, ISearchState
{
    public StateCountAnalyzer(IClock<long> clock)
    {
        Clock = clock;
    }

    public IClock<long> Clock { get; }

    public static Parameter<StateCountAnalyzer<TCandidate, TSearchState>, IClock<long>> ClockParameter { get; } =
        new(nameof(Clock), static analyzer => analyzer.Clock, static (_, value) => new(value));

    public static IReadOnlyList<IParameter> Parameters { get; } = [ClockParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    protected override IReadOnlyList<ISubstitution> CreateSubstitutions() => [];

    public override StateCount CreateExecutionNode(ResolutionScope scope) => new(scope.Results.Result<IClockReading<long>>(Clock));

    public Action<AlgorithmObservation<TCandidate, TSearchState>> CreateRecorder(RunResults results)
    {
        var result = results.Result(this);
        return _ => result.Add();
    }
}

public sealed class StateCount(IClockReading<long> clock) : IRunResult
{
    public int States { get; private set; }

    public long LastTime { get; private set; }

    internal void Add()
    {
        States++;
        LastTime = clock.Read();
    }
}
