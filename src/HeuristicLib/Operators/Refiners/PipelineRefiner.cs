using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <summary>Refines with each child refiner in turn, each on the result of the one before.</summary>
/// <remarks>Each child refiner draws from its own random stream, forked by its position.</remarks>
public sealed record PipelineRefiner<TCandidate>
    : MultiOperator<Refinement, TCandidate>
{
    public PipelineRefiner([ConfigurationArgument(nameof(ChildOperators))] IReadOnlyList<IOperator<Refinement, TCandidate>> childRefiners)
        : base(childRefiners)
    {
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        ImmutableArray<IRefinementExecutor<TCandidate>> children = [.. ChildOperators.Select(child => scope.Resolve(child))];
        return new Executor(children);
    }

    private sealed class Executor(ImmutableArray<IRefinementExecutor<TCandidate>> childRefiners)
        : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var current = candidates;
            foreach (var (refiner, index) in childRefiners.Select((refiner, index) => (refiner, index)))
            {
                current = refiner.Refine(current, random.Fork(index));
            }

            return current;
        }
    }
}

public static class PipelineRefiner
{
    public static PipelineRefiner<TCandidate> Create<TCandidate>(params IReadOnlyList<IOperator<Refinement, TCandidate>> childRefiners) => new(childRefiners);
}

public static class PipelineRefinerExtensions
{
    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        public PipelineRefiner<TCandidate> Then(params IReadOnlyList<IOperator<Refinement, TCandidate>> followingRefiners) =>
            PipelineRefiner.Create([refiner, .. followingRefiners]);
    }
}
