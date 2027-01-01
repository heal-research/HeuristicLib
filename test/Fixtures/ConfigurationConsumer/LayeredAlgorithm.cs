using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A search state around another one.</summary>
public sealed record Layer<TSearchState>(TSearchState Inner) : ISearchState
    where TSearchState : class, ISearchState;

/// <summary>A consumer's algorithm that runs its child with a search state wrapping its own, so each level has another one.</summary>
[Configuration("Consumer.LayeredAlgorithm")]
public sealed record LayeredAlgorithm<TCandidate, TSearchState> : Algorithm<LayeredAlgorithm<TCandidate, TSearchState>, TCandidate, TSearchState>
    where TSearchState : class, ISearchState
{
    /// <summary>Gets the algorithm of the next level, or <see langword="null"/> to stop.</summary>
    public IAlgorithm<TCandidate, Layer<TSearchState>>? Inner { get; init; }

    public static Parameter<LayeredAlgorithm<TCandidate, TSearchState>, IAlgorithm<TCandidate, Layer<TSearchState>>?> InnerParameter { get; } =
        new(nameof(Inner), static owner => owner.Inner, static (owner, value) => owner with { Inner = value })
        {
            IsNullable = true,
            ChildExecution = static execution => execution with { SearchState = typeof(Layer<TSearchState>) }
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [InnerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        throw new NotSupportedException();
    }
}
