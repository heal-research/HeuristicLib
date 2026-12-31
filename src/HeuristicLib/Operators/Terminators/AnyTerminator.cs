using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Terminates on a state for which any child terminator fires.</summary>
[Configuration("AnyTerminator")]
public sealed record AnyTerminator<TCandidate>
    : MultiOperator<Termination, TCandidate>
{
    public AnyTerminator(params IReadOnlyList<IOperator<Termination, TCandidate>> childOperators)
        : base(childOperators)
    {
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        ImmutableArray<ITerminationExecutor<TRunSearchState>> childTerminators = [.. ChildOperators.Select(child => scope.Resolve(child))];
        return new Executor<TRunSearchState>(childTerminators);
    }

    private sealed class Executor<TSearchState>(ImmutableArray<ITerminationExecutor<TSearchState>> childTerminators)
        : TerminationExecutor<TSearchState>
        where TSearchState : class, ISearchState
    {
        public override bool IsTerminalState(TSearchState state, IRandomNumberGenerator random) =>
            childTerminators.Index().Any(child => child.Item.IsTerminalState(state, random.Fork(child.Index)));
    }
}

public static class AnyTerminator
{
    public static AnyTerminator<TCandidate> Create<TCandidate>(params IReadOnlyList<IOperator<Termination, TCandidate>> childTerminators) =>
        new(childTerminators);
}

public static class AnyTerminatorExtensions
{
    extension<TCandidate>(IOperator<Termination, TCandidate> terminator)
    {
        /// <summary>Stops when this or any other terminator stops. On an <see cref="AnyTerminator{TCandidate}"/> the others are added to its list.</summary>
        public AnyTerminator<TCandidate> Or(params IReadOnlyList<IOperator<Termination, TCandidate>> otherTerminators) =>
            terminator is AnyTerminator<TCandidate> combined
                ? combined with { ChildOperators = [.. combined.ChildOperators, .. otherTerminators] }
                : AnyTerminator.Create([terminator, .. otherTerminators]);
    }
}
