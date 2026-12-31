using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Reads a column without a variable symbol.</summary>
internal sealed record ColumnSymbol(string Column) : FunctionSymbol($"read_{Column}", 0)
{
    protected override void Emit(IExpressionEmitter emitter) => emitter.EmitVariable(Column);
}

/// <summary>Adds two columns with arrays and returns the mean.</summary>
internal sealed record MeanSumSymbol(string First, string Second) : FunctionSymbol($"meanSum_{First}_{Second}", 0)
{
    protected override void Emit(IExpressionEmitter emitter)
    {
        emitter.EmitVariable(First);
        emitter.EmitVariable(Second);
        emitter.EmitOperation(Operation.Add);
        emitter.EmitOperation(Operation.Mean);
    }
}

/// <summary>Reads an element of a column without a variable symbol.</summary>
internal sealed record ColumnElementSymbol(string Column, int Length) : Symbol<int>($"element_{Column}", 0)
{
    protected override int CreateValue(IRandomNumberGenerator random) => random.NextInt(Length);

    protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
    {
        emitter.EmitVariable(Column);
        emitter.EmitElement(node.Value);
    }
}

/// <summary>Gives a truth value for one of many numbers that it draws, and otherwise a number.</summary>
internal sealed record RareTruthSymbol(int Count) : Symbol<int>("rareTruth", 0)
{
    protected override int CreateValue(IRandomNumberGenerator random) => random.NextInt(Count);

    protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
    {
        if (node.Value == 0)
            emitter.EmitConstant(true);
        else
            emitter.EmitConstant(1.0);
    }
}

/// <summary>Gives a truth value only if someone asks for one, and otherwise a number.</summary>
internal sealed record WantedTruthSymbol() : Symbol<bool>("wantedTruth", 0)
{
    protected override bool CreateValue(IRandomNumberGenerator random) => false;

    protected override bool TryCreateValue(IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out bool value)
    {
        value = result?.DType == DType.Boolean;
        return true;
    }

    protected override void Emit(ExpressionNode<bool> node, IExpressionEmitter emitter)
    {
        if (node.Value)
            emitter.EmitConstant(true);
        else
            emitter.EmitConstant(1.0);
    }
}

/// <summary>Adds its inputs and a number that every occurrence draws.</summary>
internal sealed record DrawnSumSymbol(int Count) : Symbol<int>("drawnSum", Count)
{
    protected override int CreateValue(IRandomNumberGenerator random) => random.NextInt(10);

    protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
    {
        emitter.EmitConstant((double)node.Value);
        for (var i = 0; i < Arity; i++)
        {
            emitter.EmitChild(i);
            emitter.EmitOperation(Operation.Add);
        }
    }
}

/// <summary>Multiplies with a digit that it only draws and changes if it knows the types.</summary>
internal sealed record DigitSymbol() : Symbol<int>("digit", 1)
{
    public override bool SupportsLocalPerturbation => true;

    protected override int CreateValue(IRandomNumberGenerator random) => 0;

    protected override bool TryCreateValue(IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out int value)
    {
        value = random.NextInt(1, 10);
        return true;
    }

    protected override bool TryPerturbValue(
        int value, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out int perturbed)
    {
        perturbed = (value % 9) + 1;
        return true;
    }

    protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitConstant((double)node.Value);
        emitter.EmitOperation(Operation.Multiply);
    }
}

/// <summary>Reads an element that only a caller can choose.</summary>
internal sealed record ChosenElementSymbol() : Symbol<int>("chosenElement", 1)
{
    protected override int CreateValue(IRandomNumberGenerator random) => 0;

    protected override bool TryCreateValue(IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out int value)
    {
        value = 0;
        return false;
    }

    protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitElement(node.Value);
    }
}

/// <summary>Adds the number 1 many times.</summary>
internal sealed record LongSumSymbol(int Count) : FunctionSymbol("longSum", 1)
{
    protected override void Emit(IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        for (var i = 0; i < Count; i++)
        {
            emitter.EmitVariable("x");
            emitter.EmitOperation(Operation.Add);
        }
    }
}

/// <summary>Adds the number 1 many times without any input.</summary>
internal sealed record LongTerminalSymbol(int Count) : FunctionSymbol("longTerminal", 0)
{
    protected override void Emit(IExpressionEmitter emitter)
    {
        emitter.EmitConstant(1.0);
        for (var i = 0; i < Count; i++)
        {
            emitter.EmitConstant(1.0);
            emitter.EmitOperation(Operation.Add);
        }
    }
}

/// <summary>Multiplies an array with a shorter part of another one of even length, and counts how often someone asks for that.</summary>
internal sealed record NeverFittingSymbol() : FunctionSymbol("neverFits", 4)
{
    private readonly int[] counter = new int[1];

    internal int Count => counter[0];

    protected override void Emit(IExpressionEmitter emitter)
    {
        counter[0]++;
        emitter.EmitChild(0);
        emitter.EmitOperation(Operation.Mean);
        emitter.EmitChild(1);
        emitter.EmitChild(2);
        emitter.EmitSegment(1..);
        emitter.EmitOperation(Operation.Dot);
        emitter.EmitOperation(Operation.Add);
        emitter.EmitChild(3);
        emitter.EmitOperation(Operation.Mean);
        emitter.EmitOperation(Operation.Add);
    }
}

/// <summary>Functions with arrays, of which only the types matter here.</summary>
internal static class ArrayFunctions
{
    private delegate void OneInput(ReadOnlyTensorSpan<double> x, Span<double> result);

    private delegate void FourInputs(
        ReadOnlyTensorSpan<double> a, ReadOnlyTensorSpan<double> b, ReadOnlyTensorSpan<double> c, ReadOnlyTensorSpan<double> d, Span<double> result);

    private delegate void ThreeInputs(ReadOnlyTensorSpan<double> a, ReadOnlyTensorSpan<double> b, ReadOnlyTensorSpan<double> c, TensorSpan<double> result);

    private delegate void Repetition(ReadOnlySpan<double> x, TensorSpan<double> result);

    /// <summary>Takes a vector of exactly one length.</summary>
    internal static ExternalFunctionSymbol TakeLength(int length)
    {
        return Symbols.Function($"take{length}", (OneInput)((_, result) => result.Fill(1.0)), ArrayShapeRule.From([length]).To([]));
    }

    /// <summary>Makes a vector with three elements from a number.</summary>
    internal static ExternalFunctionSymbol Repeat { get; } = RepeatTimes(3);

    /// <summary>Makes a vector with a certain number of elements from a number.</summary>
    internal static ExternalFunctionSymbol RepeatTimes(int count)
    {
        return Symbols.Function("repeat", (Repetition)((_, result) => result.Fill(1.0)), ArrayShapeRule.From([]).To([count]));
    }

    /// <summary>Takes a matrix and two vectors that fit to it, and returns a vector.</summary>
    internal static ExternalFunctionSymbol TakeThree { get; } = CreateTakeThree();

    /// <summary>Takes four vectors of the same length.</summary>
    internal static ExternalFunctionSymbol TakeFour { get; } = CreateTakeFour();

    private static ExternalFunctionSymbol CreateTakeThree()
    {
        var (n, k) = (ArrayShapeRule.Variable("n"), ArrayShapeRule.Variable("k"));
        return Symbols.Function("takeThree", (ThreeInputs)((_, _, _, result) => result.Fill(1.0)), ArrayShapeRule.From([n, k], [k], [n]).To([n]));
    }

    private static ExternalFunctionSymbol CreateTakeFour()
    {
        var n = ArrayShapeRule.Variable("n");
        return Symbols.Function("takeFour", (FourInputs)((_, _, _, _, result) => result.Fill(1.0)), ArrayShapeRule.From([n], [n], [n], [n]).To([]));
    }
}
