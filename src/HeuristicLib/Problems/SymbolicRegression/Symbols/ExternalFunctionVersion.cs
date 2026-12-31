using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>One method of an <see cref="ExternalFunctionSymbol"/> with its checked signature.</summary>
internal sealed record ExternalFunctionVersion
{
    private readonly Delegate compute;
    private readonly Delegate? derivative;

    private ExternalFunctionVersion(string name, DelegateSignature signature, ArrayShapeRule? shape, Delegate compute, Delegate? derivative)
    {
        Name = name;
        Inputs = signature.FindDTypes();
        Output = DelegateSignature.FindDType(signature.Result)!.Value;
        Shape = shape;
        this.compute = compute;
        this.derivative = derivative;
        Compute = DelegateAdapter.Create(compute);
        Backward = derivative is null ? null : DelegateAdapter.CreateBackward(derivative);
    }

    internal string Name { get; }

    internal ValueArray<DType> Inputs { get; }

    internal DType Output { get; }

    /// <summary>The shapes of one row, or <see langword="null"/> for a method that calculates element by element.</summary>
    internal ArrayShapeRule? Shape { get; }

    /// <summary>Takes the inputs and the result.</summary>
    internal RowCalculation Compute { get; }

    /// <summary>
    /// Takes the inputs, the result, the derivative of the output by the result and one destination for each input of type
    /// <see cref="DType.Float64"/>. It is <see langword="null"/> without a derivative.
    /// </summary>
    internal RowCalculation? Backward { get; }

    /// <summary>
    /// Returns whether the operands have the element types of the version, if necessary after turning
    /// <see cref="DType.Int32"/> into <see cref="DType.Float64"/>.
    /// </summary>
    internal bool Accepts(ReadOnlySpan<ExpressionType> operands, bool convertsIntegers)
    {
        for (var i = 0; i < operands.Length; i++)
        {
            var (operand, input) = (operands[i].DType, Inputs[i]);
            if (operand != input && !(convertsIntegers && operand == DType.Int32 && input == DType.Float64))
                return false;
        }

        return true;
    }

    // The adapters follow from the methods and are created anew for every version.
    public bool Equals(ExternalFunctionVersion? other)
    {
        return other is not null
            && Name == other.Name
            && Shape == other.Shape
            && compute.Equals(other.compute)
            && Equals(derivative, other.derivative);
    }

    public override int GetHashCode() => HashCode.Combine(Name, Inputs, compute);

    /// <param name="name">The name of the function.</param>
    /// <param name="compute">The method.</param>
    /// <param name="shape">The shapes of one row for a method that uses arrays.</param>
    /// <param name="derivative">The partial derivatives for one row of numbers, already with a suitable signature.</param>
    /// <param name="backward">The derivatives for many rows. At most one of the two is given.</param>
    internal static ExternalFunctionVersion Create(
        string name, Delegate compute, ArrayShapeRule? shape = null, Delegate? derivative = null, Delegate? backward = null)
    {
        ArgumentNullException.ThrowIfNull(compute);
        var signature = new DelegateSignature(compute);
        Require(signature.FindProblem(), nameof(compute));
        Require(signature.FindShapeProblem(shape), nameof(shape));
        if (derivative is not null)
            Require(signature.FindDerivativeProblem(), nameof(derivative));
        if (backward is not null)
            Require(signature.FindDerivativeProblem() ?? signature.FindBackwardProblem(new DelegateSignature(backward)), nameof(backward));

        return new ExternalFunctionVersion(name, signature, shape, compute, derivative ?? backward);

        void Require(string? problem, string parameterName)
        {
            if (problem is not null)
                throw new ArgumentException($"Function '{name}': {problem}", parameterName);
        }
    }
}
