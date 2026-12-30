using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Identifies what a built-in function computes, independently of its name and its evaluation.</summary>
internal enum BuiltInFunction
{
    Addition,
    Subtraction,
    Multiplication,
    Division,
    Negation,
    Exponential,
    Sine,
    Cosine,
    Tangent,
    HyperbolicTangent,
    Logarithm,
    SquareRoot,
    Absolute,
    Square,
    Cube,
    CubeRoot,
    Power,
    Root,
    AnalyticQuotient
}

/// <summary>A function that a single operation computes.</summary>
internal sealed record BuiltInFunctionSymbol : FunctionSymbol
{
    private readonly Operation operation;

    internal BuiltInFunctionSymbol(BuiltInFunction function, string name, Operation operation)
        : base(name, OperationCatalog.GetInfo(operation).Arity)
    {
        Function = function;
        this.operation = operation;
    }

    internal BuiltInFunction Function { get; }

    public bool Equals(BuiltInFunctionSymbol? other) => other is not null && Function == other.Function;

    public override int GetHashCode() => HashCode.Combine(typeof(BuiltInFunctionSymbol), Function);

    internal override void EmitNode(ExpressionNode node, ISymbolEmitter emitter)
    {
        for (var i = 0; i < Arity; i++)
            emitter.EmitChild(i);

        emitter.EmitOperation(operation);
    }
}
