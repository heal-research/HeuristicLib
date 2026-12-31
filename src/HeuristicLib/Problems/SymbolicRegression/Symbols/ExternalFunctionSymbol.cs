namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A function that a C# method calculates. The <c>Function</c> methods of <see cref="Symbols"/> create it.</summary>
/// <remarks>Two such functions are equal if they have the same name and the same methods and shape rules.</remarks>
public sealed record ExternalFunctionSymbol : FunctionSymbol
{
    internal ExternalFunctionSymbol(string name, ValueArray<ExternalFunctionVersion> versions)
        : base(name, versions[0].Inputs.Count)
    {
        Versions = versions;
    }

    internal ValueArray<ExternalFunctionVersion> Versions { get; }

    /// <summary>Returns the function with a further version for other input types.</summary>
    /// <remarks>
    /// The version with exactly the types of the inputs calculates. Without one, it is the only version that fits after
    /// turning <see cref="int"/> inputs into <see cref="double"/>. If none or several fit, compiling the formula fails.
    /// </remarks>
    /// <param name="compute">
    /// The method, by the rules of <see cref="Symbols.Function(string, Delegate, ArrayShapeRule?, Delegate?)"/>.
    /// </param>
    /// <param name="shape">The shapes of one row, exactly if the method uses arrays.</param>
    /// <param name="backward">The derivative, by the same rules.</param>
    /// <exception cref="ArgumentException">
    /// The method, the rule or the derivative is unsuitable, or a version has these input types already.
    /// </exception>
    public ExternalFunctionSymbol Overload(Delegate compute, ArrayShapeRule? shape = null, Delegate? backward = null)
    {
        var version = ExternalFunctionVersion.Create(Name, compute, shape, backward: backward);
        if (version.Inputs.Count != Arity)
        {
            throw new ArgumentException(
                $"Function '{Name}': The method has {version.Inputs.Count} inputs, but the other versions have {Arity}.", nameof(compute));
        }

        if (Versions.Any(other => other.Inputs == version.Inputs))
        {
            throw new ArgumentException(
                $"Function '{Name}': Another version already has the input types {version.Inputs}.", nameof(compute));
        }

        return new ExternalFunctionSymbol(Name, [.. Versions, version]);
    }

    protected override void Emit(IExpressionEmitter emitter)
    {
        for (var i = 0; i < Arity; i++)
            emitter.EmitChild(i);

        emitter.EmitCall(Versions);
    }
}
