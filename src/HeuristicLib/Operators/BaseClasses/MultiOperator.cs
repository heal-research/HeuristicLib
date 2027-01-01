namespace HEAL.HeuristicLib.Operators;

/// <summary>An operator configuration with an ordered collection of children supporting the same operation.</summary>
/// <remarks>
/// The base accepts an empty child collection, which the derived construction hook reads from
/// <see cref="ChildOperators"/>. Each composition decides
/// what no children mean: <see cref="Composition.ChoosePerItemOperator{TOperation, TCandidate}"/> and
/// <see cref="Composition.ChoosePerInvocationOperator{TOperation, TCandidate}"/> reject them when they are validated, and
/// <see cref="AnyTerminator{TCandidate}"/> and <see cref="AllTerminator{TCandidate}"/> return a fixed result.
/// </remarks>
public abstract partial record MultiOperator<TOperation, TCandidate> : Operator<TOperation, TCandidate>, IOperatorContract<TCandidate>
    where TOperation : IOperation<TOperation>
{
    protected MultiOperator(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators)
    {
        ChildOperators = childOperators.ToValueArray();
    }

    /// <summary>The operators to combine, in order.</summary>
    [Parameter]
    public ValueArray<IOperator<TOperation, TCandidate>> ChildOperators { get; init; }

    public virtual bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures(ChildOperators, invariant);

    public virtual bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Restores(ChildOperators, invariant);

    public virtual ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>(ChildOperators);
}
