using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <summary>Mutates with each child mutator in turn, each on the result of the one before.</summary>
/// <remarks>Each child mutator draws from its own random stream, forked by its position.</remarks>
[Configuration("PipelineMutator")]
public sealed record PipelineMutator<TCandidate> : MultiOperator<Mutation, TCandidate>
{
    public PipelineMutator(IReadOnlyList<IOperator<Mutation, TCandidate>> childOperators)
        : base(childOperators)
    {
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        ImmutableArray<IMutationExecutor<TCandidate>> childMutators = [.. ChildOperators.Select(child => scope.Resolve(child))];
        return new Executor(childMutators);
    }

    private sealed class Executor(ImmutableArray<IMutationExecutor<TCandidate>> childMutators)
        : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            var current = parents;
            foreach (var (mutator, index) in childMutators.Select((mutator, index) => (mutator, index)))
            {
                current = mutator.Mutate(current, random.Fork(index));
            }

            return current;
        }
    }
}

public static class PipelineMutator
{
    public static PipelineMutator<TCandidate> Create<TCandidate>(params IReadOnlyList<IOperator<Mutation, TCandidate>> childMutators) => new(childMutators);
}

public static class PipelineMutatorExtensions
{
    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        public PipelineMutator<TCandidate> Then(params IReadOnlyList<IOperator<Mutation, TCandidate>> followingMutators) =>
            PipelineMutator.Create([mutator, .. followingMutators]);
    }
}
