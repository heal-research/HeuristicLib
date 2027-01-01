using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Gives an operator configuration a name and forwards its executor and controls unchanged.</summary>
/// <remarks>The wrapper and child remain separate configurations; selecting by name selects the wrapper.</remarks>
[Configuration("NamedOperator")]
public sealed partial record NamedOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>, INamedConfiguration
    where TOperation : IOperation<TOperation>
{
    public NamedOperator(IOperator<TOperation, TCandidate> childOperator, string name) : base(childOperator)
    {
        Name = name;
    }

    /// <inheritdoc/>
    [Parameter]
    public string Name { get; init; }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        return scope.ResolveOperator(ChildOperator);
    }
}

public static class NamedOperator
{
    public static NamedOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, string name)
        where TOperation : IOperation<TOperation> => new(childOperator, name);
}

public static class NamedOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : IOperation<TOperation>
    {
        public NamedOperator<TOperation, TCandidate> Named(string name) => new(source, name);
    }
}
