using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Algorithms;

/// <param name="ChildAlgorithm">The algorithm to run inside this one.</param>
/// <remarks>A wrapping algorithm resolves its child through the scope and builds its executor around the result.</remarks>
public abstract partial record WrappingAlgorithm<TCandidate, TSearchState>(
    [property: Parameter] IAlgorithm<TCandidate, TSearchState> ChildAlgorithm)
    : IAlgorithm<TCandidate, TSearchState>
    where TSearchState : class, ISearchState
{
    void IConfigurationNode.Validate(ValidationContext context) => Validate(context);

    /// <inheritdoc cref="IConfigurationNode.Validate"/>
    protected virtual void Validate(ValidationContext context)
    {
    }

    public virtual bool Supports(ExecutionSignature execution) => SupportsExecution(execution);

    internal static bool SupportsExecution(ExecutionSignature execution) => execution.SearchState == typeof(TSearchState);

    IAlgorithmExecutor<TSearchState> IAlgorithm<TCandidate, TSearchState>.CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) => CreateExecutor(scope);

    /// <inheritdoc cref="IAlgorithm{TCandidate, TSearchState}.CreateExecutor{TSearchSpace, TProblem}"/>
    protected abstract IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>;
}

public abstract class WrappingAlgorithmExecutor<TSearchState>(IAlgorithmExecutor<TSearchState> childAlgorithm)
    : AlgorithmExecutor<TSearchState>
    where TSearchState : class, ISearchState
{
    protected IAlgorithmExecutor<TSearchState> ChildAlgorithm { get; } = childAlgorithm;
}
