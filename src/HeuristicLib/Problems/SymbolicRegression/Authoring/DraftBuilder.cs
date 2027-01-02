using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Turns a draft into nodes, with one method for each kind of draft.</summary>
internal abstract class DraftBuilder
{
    private readonly Dictionary<string, ExpressionDraft> firstUseByName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ExpressionNode> nodeByName = new(StringComparer.Ordinal);

    internal abstract ExpressionNode BuildVariable(VariableDraft draft);

    internal abstract ExpressionNode BuildConstant(ConstantDraft draft);

    /// <summary>Builds a use of a parameter. All uses of a name must be written in the same way, and they become one node.</summary>
    internal ExpressionNode BuildParameter(ParameterDraft draft)
    {
        if (draft.Symbol.ParameterName is not string name)
            return BuildNewParameter(draft);

        if (IsFirstUse(name, draft))
            nodeByName.Add(name, BuildNewParameter(draft));
        return nodeByName[name];
    }

    /// <summary>Returns whether a name of a shared parameter is new, and throws if an earlier use was written in another way.</summary>
    /// <param name="name">The name.</param>
    /// <param name="draft">The parameter, or the function that shares it, without the inputs of this use.</param>
    protected bool IsFirstUse(string name, ExpressionDraft draft)
    {
        if (firstUseByName.TryAdd(name, draft))
            return true;
        if (draft.Equals(firstUseByName[name]))
            return false;

        var difference = ParameterDraft.DescribeDifference(name, firstUseByName[name], draft);
        throw new InvalidOperationException($"{difference} Write it in the same way at every use. In C#, write it once and reuse the variable.");
    }

    internal abstract ExpressionNode BuildFunction(FunctionDraft draft);

    internal abstract ExpressionNode BuildValue<TNodeValue>(ValueDraft<TNodeValue> draft)
        where TNodeValue : IEquatable<TNodeValue>;

    internal abstract ExpressionNode BuildArgument(ArgumentDraft draft);

    /// <summary>Builds an unnamed parameter or the first use of a name.</summary>
    protected abstract ExpressionNode BuildNewParameter(ParameterDraft draft);

    protected ImmutableArray<ExpressionNode> BuildInputs(ValueArray<ExpressionDraft> inputs)
    {
        // A sum of thousands of terms is nested as deeply as it is long. A stack overflow would end the process.
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new InvalidOperationException("The expression is nested too deeply.");

        return [.. inputs.Select(input => input.BuildNode(this))];
    }
}
