using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer's analyzer that accepts every observation: how many there were.</summary>
[Configuration("Consumer.AnyObservationAnalyzer")]
public sealed class AnyObservationAnalyzer : Analyzer<ObservationCount>, IObservationReceiver<object>
{
    protected override IReadOnlyList<ISubstitution> CreateSubstitutions() => [];

    public override ObservationCount CreateExecutionNode(ResolutionScope scope) => new();

    public Action<object> CreateRecorder(RunResults results)
    {
        var result = results.Result(this);
        return _ => result.Add();
    }
}

public sealed class ObservationCount : IRunResult
{
    public int Value { get; private set; }

    internal void Add()
    {
        Value++;
    }
}
