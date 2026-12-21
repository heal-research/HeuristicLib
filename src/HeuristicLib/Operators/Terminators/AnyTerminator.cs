using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

public sealed record AnyTerminator<TCandidate>
    : MultiOperator<Termination, TCandidate>
{
    public AnyTerminator([ConfigurationArgument(nameof(ChildOperators))] params IReadOnlyList<IOperator<Termination, TCandidate>> childTerminators)
        : base(childTerminators)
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
        public AnyTerminator<TCandidate> Or(params IReadOnlyList<IOperator<Termination, TCandidate>> otherTerminators) =>
            AnyTerminator.Create([terminator, .. otherTerminators]);
    }
}
