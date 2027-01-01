using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Gives an algorithm configuration a name and forwards its execution unchanged.</summary>
/// <remarks>The wrapper and its child are separate configurations; selecting by name selects the wrapper.</remarks>
[Configuration("NamedAlgorithm")]
public sealed partial record NamedAlgorithm<TCandidate, TSearchState> : WrappingAlgorithm<TCandidate, TSearchState>, INamedConfiguration
    where TSearchState : class, ISearchState
{
    public NamedAlgorithm(IAlgorithm<TCandidate, TSearchState> childAlgorithm, string name)
        : base(childAlgorithm)
    {
        Name = name;
    }

    /// <inheritdoc/>
    [Parameter]
    public string Name { get; init; }

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        scope.Resolve(ChildAlgorithm);
}

public static class NamedAlgorithm
{
    public static NamedAlgorithm<TCandidate, TSearchState> Create<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> childAlgorithm, string name)
        where TSearchState : class, ISearchState => new(childAlgorithm, name);

    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        public NamedAlgorithm<TCandidate, TSearchState> Named(string name) => Create(algorithm, name);
    }
}
