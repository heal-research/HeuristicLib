using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>Counts one boundary of its child algorithm, such as the states it yields or the calls that start, into a counter.</summary>
/// <typeparam name="TCandidate">The candidate type.</typeparam>
/// <typeparam name="TSearchState">The state type of the algorithm.</typeparam>
/// <typeparam name="TObservation">
/// What is counted, such as the calls that start or the states the algorithm yields.
/// </typeparam>
/// <remarks><typeparamref name="TObservation"/> says which boundary is counted. A configuration document names it in the
/// <c>Observation</c> setting, such as <c>Calls</c> or <c>Iterations</c>. A terminator reading the same counter sees these counts
/// wherever the wrapper is placed.</remarks>
[Configuration("CountedAlgorithm")]
public sealed record CountedAlgorithm<TCandidate, TSearchState, [ConfigurationChoice("Observation")] TObservation> : WrappingAlgorithm<TCandidate, TSearchState>
    where TSearchState : class, ISearchState
    where TObservation : IAlgorithmObservation<TCandidate, TSearchState, TObservation>
{
    public CountedAlgorithm(IAlgorithm<TCandidate, TSearchState> childAlgorithm, IConfigurationNode<CountAccumulator> counter)
        : base(childAlgorithm)
    {
        Counter = counter;
    }

    /// <summary>The counter to count into.</summary>
    public IConfigurationNode<CountAccumulator> Counter { get; init; }

    public static Parameter<CountedAlgorithm<TCandidate, TSearchState, TObservation>, IConfigurationNode<CountAccumulator>> CounterParameter { get; } =
        new(nameof(Counter), static counted => counted.Counter, static (counted, value) => counted with { Counter = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [CounterParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        var counter = scope.Resolve(Counter);
        return TObservation.Wrap(scope.Resolve(ChildAlgorithm), ChildAlgorithm, observation =>
        {
            if (observation.Counts)
                counter.IncrementBy(1);
        }, scope.Problem);
    }
}

public static class CountedAlgorithmExtensions
{
    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>Counts a boundary of an algorithm wherever this configuration holds it, such as <c>ga.Counting(ga.Iterations, out var iterations)</c>.</summary>
        /// <param name="target">The boundary to count. Its algorithm is matched by reference, and it is an error when this configuration does not hold it.</param>
        /// <param name="counter">Receives the new counter, which <c>run.Result(counter).CurrentCount</c> reads and a terminator can check.</param>
        /// <returns>The interface, because the target may be this algorithm itself, which the wrapper then replaces.</returns>
        public IAlgorithm<TCandidate, TSearchState> Counting<TObservation>(AlgorithmSource<TCandidate, TSearchState, TObservation> target, out Counter counter)
            where TObservation : IAlgorithmObservation<TCandidate, TSearchState, TObservation>
        {
            var created = new Counter();
            counter = created;
            return algorithm.Substitute(target.Counting(created));
        }
    }
}
