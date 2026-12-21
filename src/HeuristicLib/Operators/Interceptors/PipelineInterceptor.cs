using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <summary>Transforms the search state with each child interceptor in turn, each on the result of the one before.</summary>
/// <remarks>Each child interceptor draws from its own random stream, forked by its position.</remarks>
public sealed record PipelineInterceptor<TCandidate, TSearchState>
    : MultiOperator<Interception<TSearchState>, TCandidate>
    where TSearchState : class, ISearchState
{
    public PipelineInterceptor([ConfigurationArgument(nameof(ChildOperators))] IReadOnlyList<IOperator<Interception<TSearchState>, TCandidate>> childInterceptors)
        : base(childInterceptors)
    {
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        ImmutableArray<IInterceptionExecutor<TSearchState>> childInterceptors = [.. ChildOperators.Select(child => scope.Resolve(child))];
        return new Executor(childInterceptors);
    }

    private sealed class Executor(ImmutableArray<IInterceptionExecutor<TSearchState>> childInterceptors)
        : InterceptionExecutor<TSearchState>
    {
        public override TSearchState Transform(TSearchState currentState, TSearchState? previousState, IRandomNumberGenerator random)
        {
            var transformedState = currentState;
            foreach (var (interceptor, index) in childInterceptors.Select((interceptor, index) => (interceptor, index)))
            {
                transformedState = interceptor.Transform(transformedState, previousState, random.Fork(index));
            }

            return transformedState;
        }
    }
}

public static class PipelineInterceptor
{
    public static PipelineInterceptor<TCandidate, TSearchState> Create<TCandidate, TSearchState>(params IReadOnlyList<IOperator<Interception<TSearchState>, TCandidate>> childInterceptors)
        where TSearchState : class, ISearchState =>
        new(childInterceptors);
}

public static class PipelineInterceptorExtensions
{
    extension<TCandidate, TSearchState>(IOperator<Interception<TSearchState>, TCandidate> interceptor)
        where TSearchState : class, ISearchState
    {
        public PipelineInterceptor<TCandidate, TSearchState> Then(params IReadOnlyList<IOperator<Interception<TSearchState>, TCandidate>> followingInterceptors) =>
            PipelineInterceptor.Create([interceptor, .. followingInterceptors]);
    }
}
