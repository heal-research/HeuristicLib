using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Runs its children in order, each on the result of the one before.</summary>
/// <remarks>Each child draws from its own random stream, forked by its position. Without children the input is returned unchanged.</remarks>
[Configuration("PipelineOperator")]
public sealed record PipelineOperator<TOperation, TCandidate> : MultiOperator<TOperation, TCandidate>, ISequentialOperator
    where TOperation : IChainableOperation<TOperation>
{
    public PipelineOperator(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators) : base(childOperators)
    {
    }

    public IReadOnlyList<IOperator> Stages => ChildOperators;

    public override bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public override bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public override ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.Chain<TCandidate, TSearchState>([.. ChildOperators.Select(child => scope.ResolveOperator(child))], scope.CancellationToken);
}

public static class PipelineOperator
{
    public static PipelineOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(params IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators)
        where TOperation : IChainableOperation<TOperation> => new(childOperators);
}

public static class PipelineOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : IChainableOperation<TOperation>
    {
        /// <summary>Runs further operators after this one. On a pipeline they are added to its list, so chained calls make one pipeline.</summary>
        /// <remarks>
        /// The result is a new pipeline that holds the steps and not the pipeline it was called on. Use
        /// <see cref="PipelineOperator.Create{TOperation, TCandidate}"/> to keep a pipeline as one step of another.
        /// </remarks>
        public PipelineOperator<TOperation, TCandidate> Then(params IReadOnlyList<IOperator<TOperation, TCandidate>> followingOperators) =>
            source is PipelineOperator<TOperation, TCandidate> pipeline
                ? pipeline with { ChildOperators = [.. pipeline.ChildOperators, .. followingOperators] }
                : new([source, .. followingOperators]);
    }
}
