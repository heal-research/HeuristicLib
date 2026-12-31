using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Terminates on a state for which every child terminator fires.</summary>
/// <remarks>
/// Every child checks every state, also after another child did not fire. A child that counts states, such as
/// <see cref="AfterIterationsTerminator{TCandidate}"/>, therefore counts all of them, whatever the order of the children.
/// <see cref="AnyTerminator{TCandidate}"/> stops at the first child that fires instead.
/// </remarks>
[Configuration("AllTerminator")]
public sealed record AllTerminator<TCandidate>
    : MultiOperator<Termination, TCandidate>
{
    public AllTerminator(params IReadOnlyList<IOperator<Termination, TCandidate>> childOperators)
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
        public override bool IsTerminalState(TSearchState state, IRandomNumberGenerator random)
        {
            var isTerminal = true;
            foreach (var (index, terminator) in childTerminators.Index())
            {
                // This operator does not short-circuit, so every child sees the state.
                isTerminal &= terminator.IsTerminalState(state, random.Fork(index));
            }

            return isTerminal;
        }
    }
}

public static class AllTerminator
{
    public static AllTerminator<TCandidate> Create<TCandidate>(params IReadOnlyList<IOperator<Termination, TCandidate>> childTerminators) =>
        new(childTerminators);
}

public static class AllTerminatorExtensions
{
    extension<TCandidate>(IOperator<Termination, TCandidate> terminator)
    {
        /// <summary>Stops when this and all other terminators stop. On an <see cref="AllTerminator{TCandidate}"/> the others are added to its list.</summary>
        public AllTerminator<TCandidate> And(params IReadOnlyList<IOperator<Termination, TCandidate>> otherTerminators) =>
            terminator is AllTerminator<TCandidate> combined
                ? combined with { ChildOperators = [.. combined.ChildOperators, .. otherTerminators] }
                : AllTerminator.Create([terminator, .. otherTerminators]);
    }
}
