using System.Numerics.Tensors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The inputs and the result of a method that a user wrote for formulas.</summary>
/// <remarks>
/// A method for numbers takes one number per input and returns the result. A method for many rows takes read-only spans and
/// writes the result into its last parameter. Only the constructor reads the signature by reflection.
/// </remarks>
internal sealed class DelegateSignature
{
    private const string ElementTypes = "double, int or bool";

    internal DelegateSignature(Delegate method)
    {
        var invoke = method.GetType().GetMethod("Invoke")!;
        Parameters = [.. invoke.GetParameters().Select(parameter => parameter.ParameterType)];
        IsForNumbers = invoke.ReturnType != typeof(void);
        Inputs = IsForNumbers ? Parameters : [.. Parameters.SkipLast(1)];
        Result = IsForNumbers ? invoke.ReturnType : Parameters.LastOrDefault(typeof(void));
    }

    internal ImmutableArray<Type> Parameters { get; }

    internal ImmutableArray<Type> Inputs { get; }

    internal Type Result { get; }

    /// <summary>Whether the method returns the result for one number per input.</summary>
    internal bool IsForNumbers { get; }

    private bool UsesArrays => Inputs.Append(Result).Any(IsArray);

    /// <summary>Returns why the method cannot be a function of a formula, or <see langword="null"/> if it can.</summary>
    internal string? FindProblem()
    {
        if (IsForNumbers && !IsNumber(Result))
            return $"The method returns {Describe(Result)}, but a result must be {ElementTypes}.";
        if (!IsForNumbers && !IsView(Result, typeof(Span<>), typeof(TensorSpan<>)))
        {
            return $"The method returns nothing, so its last parameter must be a Span or TensorSpan of {ElementTypes} for the result"
                + (Parameters.IsEmpty ? "." : $", not {Describe(Result)}.");
        }
        if (Inputs.IsEmpty)
            return "The method needs at least one input.";

        for (var i = 0; i < Inputs.Length; i++)
        {
            if (IsForNumbers && !IsNumber(Inputs[i]))
                return $"Input {i + 1} is {Describe(Inputs[i])}, but a method that returns its result takes only {ElementTypes}.";
            if (!IsForNumbers && !IsView(Inputs[i], typeof(ReadOnlySpan<>), typeof(ReadOnlyTensorSpan<>)))
            {
                return $"Input {i + 1} is {Describe(Inputs[i])}, "
                    + $"but a method for many rows takes only a ReadOnlySpan or ReadOnlyTensorSpan of {ElementTypes}.";
            }
        }

        return null;
    }

    /// <summary>Returns why the rule does not describe the method, or <see langword="null"/> if it does.</summary>
    internal string? FindShapeProblem(ArrayShapeRule? shape)
    {
        if (shape is null)
            return UsesArrays ? "The method uses arrays and therefore needs a shape rule, such as ArrayShapeRule.From([n]).To([])." : null;
        if (!UsesArrays)
            return "Only a method with a ReadOnlyTensorSpan or TensorSpan has a shape rule. This one calculates element by element.";
        if (shape.Inputs.Count != Inputs.Length)
            return $"The shape rule {shape} has another number of inputs than the method, which has {Inputs.Length}.";

        for (var i = 0; i < Inputs.Length; i++)
        {
            if (IsArray(Inputs[i]) == shape.Inputs[i].IsEmpty)
                return $"Input {i + 1} is {Describe(Inputs[i])}, which does not fit {shape.Inputs[i]} in the shape rule {shape}.";
        }

        return IsArray(Result) == shape.Output.IsEmpty
            ? $"The result is {Describe(Result)}, which does not fit {shape.Output} in the shape rule {shape}."
            : null;
    }

    /// <summary>Returns why the function has no derivative, or <see langword="null"/> if it can have one.</summary>
    internal string? FindDerivativeProblem()
    {
        if (FindDType(Result) != DType.Float64)
            return $"A result of type {Describe(GetElementType(Result))} has no derivative.";

        return FindDTypes().Contains(DType.Float64) ? null : "Without an input of type double, there is no derivative.";
    }

    /// <summary>Returns why another method cannot calculate the derivatives for many rows, or <see langword="null"/> if it can.</summary>
    internal string? FindBackwardProblem(DelegateSignature backward)
    {
        var inputs = Inputs.Select(input => IsForNumbers ? typeof(ReadOnlySpan<>).MakeGenericType(input) : input);
        var result = IsArray(Result) ? typeof(ReadOnlyTensorSpan<double>) : typeof(ReadOnlySpan<double>);
        var destinations = Inputs.Where(input => FindDType(input) == DType.Float64)
            .Select(input => IsArray(input) ? typeof(TensorSpan<double>) : typeof(Span<double>));
        Type[] expected = [.. inputs, result, result, .. destinations];
        return !backward.IsForNumbers && backward.Parameters.SequenceEqual(expected)
            ? null
            : $"The derivative must return nothing and take ({string.Join(", ", expected.Select(Describe))}): the inputs, the result, "
                + "the derivative by the result and a destination for each input of type double.";
    }

    /// <summary>Returns the element types of the inputs, once the method is known to be suitable.</summary>
    internal ValueArray<DType> FindDTypes() => [.. Inputs.Select(input => FindDType(input)).OfType<DType>()];

    internal static DType? FindDType(Type type)
    {
        var elementType = GetElementType(type);
        if (elementType == typeof(double))
            return DType.Float64;
        if (elementType == typeof(int))
            return DType.Int32;

        return elementType == typeof(bool) ? DType.Boolean : null;
    }

    internal static Type GetElementType(Type type) => type.IsGenericType ? type.GetGenericArguments()[0] : type;

    private static bool IsNumber(Type type) => !type.IsGenericType && FindDType(type) is not null;

    private static bool IsArray(Type type) => IsView(type, typeof(ReadOnlyTensorSpan<>), typeof(TensorSpan<>));

    private static bool IsView(Type type, params ReadOnlySpan<Type> definitions)
    {
        return type.IsGenericType && definitions.Contains(type.GetGenericTypeDefinition()) && FindDType(type) is not null;
    }

    private static string Describe(Type type)
    {
        // A type inside a generic one is generic as well, but its own name may have no backtick.
        if (type.IsGenericType)
            return $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(Describe))}>";

        return Type.GetTypeCode(type) switch
        {
            TypeCode.Double => "double",
            TypeCode.Int32 => "int",
            TypeCode.Boolean => "bool",
            _ => type.Name
        };
    }
}
