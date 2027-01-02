namespace HEAL.HeuristicLib.Operators;

/// <summary>An operator configuration with one child supporting the same operation.</summary>
public abstract partial record WrappingOperator<TOperation, TCandidate> : Operator<TOperation, TCandidate>, IOperatorContract<TCandidate>
    where TOperation : IOperation<TOperation>
{
    protected WrappingOperator(IOperator<TOperation, TCandidate> childOperator)
    {
        ChildOperator = childOperator;
    }

    /// <summary>The operator to run inside this one.</summary>
    [Parameter]
    public IOperator<TOperation, TCandidate> ChildOperator { get; init; }

    public virtual bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([ChildOperator], invariant);

    public virtual bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Restores([ChildOperator], invariant);

    public virtual ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([ChildOperator]);
}
