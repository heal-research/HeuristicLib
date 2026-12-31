using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Decides which types a calculation takes and gives. The compiler and the search both ask here, so they always agree.</summary>
internal static class TypeRules
{
    /// <summary>Returns why expressions cannot read a column, or <see langword="null"/> if they can.</summary>
    internal static string? FindColumnProblem(DataSchema schema, string columnName)
    {
        if (!schema.TryGet(columnName, out var column))
            return $"Column '{columnName}' is missing.";
        if (column.DType is not (DType.Float64 or DType.Int32 or DType.Boolean))
            return $"Column '{columnName}' has elements of type {column.DType}, but a formula reads only Float64, Int32 and Boolean.";

        return null;
    }

    /// <summary>Finds the type of the result of an operation.</summary>
    /// <param name="info">An operation with operands that is not a call of a method of the user.</param>
    /// <param name="operands">The types of the operands.</param>
    /// <param name="result">The type of the result.</param>
    /// <param name="firstConverted">
    /// The position from which on integer operands must become <see cref="DType.Float64"/>. It is the number of operands if none must.
    /// </param>
    /// <returns><see cref="TypeProblem.None"/>, or why the operation cannot calculate with the operands.</returns>
    internal static TypeProblem Resolve(
        in NumericOperationInfo info, ReadOnlySpan<ExpressionType> operands, out ExpressionType result, out int firstConverted)
    {
        result = default;
        firstConverted = operands.Length;
        switch (info.Kind)
        {
            case OperationKind.Conversion:
                result = new ExpressionType(GetTargetType(info.Operation), operands[0].Shape);
                return TypeProblem.None;
            case OperationKind.Reduction:
                return ResolveReduction(info.Operation, operands, out result, out firstConverted);
            case OperationKind.Selection:
                return ResolveSelection(info.Operation, operands, out result, out firstConverted);
            case OperationKind.Logic when !AreAll(operands, DType.Boolean):
                return TypeProblem.NeedsBooleans;
            case OperationKind.Logic:
            case OperationKind.Comparison when info.Operation is Operation.Equal or Operation.NotEqual && AreAll(operands, DType.Boolean):
                return Broadcast(DType.Boolean, operands, out result);
        }

        if (HasBoolean(operands))
            return TypeProblem.NeedsNumbers;

        var isCalculation = info.Kind == OperationKind.Calculation;
        if (isCalculation && TypedKernels.HasInt32Form(info.Operation) && AreAll(operands, DType.Int32))
            return Broadcast(DType.Int32, operands, out result);

        firstConverted = 0;
        return Broadcast(isCalculation ? DType.Float64 : DType.Boolean, operands, out result);
    }

    /// <summary>Returns the end of a sentence that starts with the symbol, such as "cannot calculate with Boolean".</summary>
    internal static string Describe(TypeProblem problem, ReadOnlySpan<ExpressionType> operands)
    {
        var types = Join(operands);
        return problem switch
        {
            TypeProblem.NeedsBooleans => $"needs Boolean values, not {types}. Compare a number, or convert it with ToBoolean.",
            TypeProblem.NeedsNumbers => $"cannot calculate with {types}. Convert a Boolean value with ToFloat64 or ToInt32 first.",
            TypeProblem.ShapesDiffer =>
                $"cannot combine {types}. Aligned at the last one, two dimensions must be equal or one of them 1, "
                + $"and the result cannot have more than {int.MaxValue} elements.",
            TypeProblem.BranchShapesDiffer => Describe(TypeProblem.ShapesDiffer, operands[1..]),
            TypeProblem.NeedsEqualVectors => $"needs two vectors of the same length in each row, not {types}.",
            TypeProblem.NeedsArray => $"needs an array with at least one element in each row, not {operands[0]}.",
            TypeProblem.NeedsCondition => $"needs a Boolean condition, not {operands[0]}. Compare a number, or convert it with ToBoolean.",
            TypeProblem.NeedsConditionPerRow =>
                $"needs one Boolean value for each row, not {operands[0]}. Reduce it with Any or All, or select elements with Where.",
            TypeProblem.BranchesDiffer =>
                $"cannot select from {operands[1]} and {operands[2]}. Convert the Boolean value with ToFloat64 or ToInt32 first.",
            _ => $"cannot calculate with {types}."
        };
    }

    /// <summary>Finds the version of a method that takes the operands, and the type of its result.</summary>
    /// <remarks>
    /// A version with exactly the element types wins. Without one, it is the only version that fits after turning integers
    /// into <see cref="DType.Float64"/>.
    /// </remarks>
    internal static bool TryResolveCall(
        ValueArray<ExternalFunctionVersion> versions, ReadOnlySpan<ExpressionType> operands,
        [NotNullWhen(true)] out ExternalFunctionVersion? version, out ExpressionType result)
    {
        result = default;
        version = FindVersion(versions, operands);
        if (version is null)
            return false;
        if (version.Shape is null)
            return Broadcast(version.Output, operands, out result) == TypeProblem.None;

        var fits = version.Shape.TryGetOutput(operands, out var shape);
        result = new ExpressionType(version.Output, shape);
        return fits;
    }

    /// <summary>Returns whether some types of the open operands could let a version take the others.</summary>
    /// <param name="versions">The versions.</param>
    /// <param name="operands">The types of the operands, of which <see langword="null"/> is open.</param>
    internal static bool CanResolveCall(ValueArray<ExternalFunctionVersion> versions, ReadOnlySpan<ExpressionType?> operands)
    {
        var completed = new ExpressionType[operands.Length];
        foreach (var version in versions)
        {
            // One number fits to every shape in a method that calculates element by element.
            for (var i = 0; i < completed.Length; i++)
                completed[i] = operands[i] ?? new ExpressionType(version.Inputs[i]);

            if (!version.Accepts(completed, convertsIntegers: true))
                continue;
            if (version.Shape is null ? Broadcast(version.Output, completed, out _) == TypeProblem.None : version.Shape.TryMatch(operands, out _))
                return true;
        }

        return false;
    }

    /// <summary>Returns why <see cref="TryResolveCall"/> fails, as the end of a sentence that starts with the symbol.</summary>
    internal static string DescribeCallProblem(ValueArray<ExternalFunctionVersion> versions, ReadOnlySpan<ExpressionType> operands)
    {
        var types = Join(operands);
        if (FindVersion(versions, operands) is ExternalFunctionVersion version)
        {
            return version.Shape is null
                ? Describe(TypeProblem.ShapesDiffer, operands)
                : $"cannot calculate with {types}, because its shape rule is {version.Shape}.";
        }

        var candidates = new List<ExternalFunctionVersion>();
        foreach (var candidate in versions)
        {
            if (candidate.Accepts(operands, convertsIntegers: true))
                candidates.Add(candidate);
        }

        return candidates.Count == 0
            ? $"has no version for {types}. It has {JoinInputs(versions)}. Only an Int32 becomes a Float64 by itself."
            : $"has several versions that {types} fits after a conversion: {JoinInputs(candidates)}. Convert the inputs with ToFloat64.";
    }

    /// <summary>Finds the type of one element along the first dimension of an array, and its position from the start.</summary>
    internal static bool TryGetElement(ExpressionType array, Index index, out ExpressionType result, out int position)
    {
        result = default;
        position = 0;
        if (array.Shape.Rank == 0)
            return false;

        position = index.GetOffset(array.Shape[0]);
        if (position < 0 || position >= array.Shape[0])
            return false;

        result = array with { Shape = array.Shape[1..] };
        return true;
    }

    /// <summary>Finds the type of a segment along the first dimension of an array, and its position from the start.</summary>
    internal static bool TryGetSegment(ExpressionType array, Range range, out ExpressionType result, out int position)
    {
        result = default;
        position = 0;
        if (array.Shape.Rank == 0)
            return false;

        var length = array.Shape[0];
        position = range.Start.GetOffset(length);
        var end = range.End.GetOffset(length);
        if (position < 0 || end > length || position >= end)
            return false;

        result = array with { Shape = ArrayShape.Create([end - position, .. array.Shape[1..]]) };
        return true;
    }

    /// <summary>Returns why an element or a segment does not exist, as the end of a sentence that starts with the symbol.</summary>
    /// <param name="array">The type of the value.</param>
    /// <param name="missing">What is missing, such as "no element at position 70".</param>
    internal static string DescribePositionProblem(ExpressionType array, string missing)
    {
        return array.Shape.Rank == 0
            ? $"needs an array in each row, not {array}."
            : $"finds {missing} of an array with length {array.Shape[0]} along its first dimension.";
    }

    private static TypeProblem ResolveReduction(
        Operation operation, ReadOnlySpan<ExpressionType> operands, out ExpressionType result, out int firstConverted)
    {
        result = default;
        firstConverted = operands.Length;
        var isLogic = operation is Operation.Any or Operation.All;
        if (isLogic && operands[0].DType != DType.Boolean)
            return TypeProblem.NeedsBooleans;
        if (!isLogic && HasBoolean(operands))
            return TypeProblem.NeedsNumbers;
        if (operation == Operation.Dot && (operands[0].Shape.Rank != 1 || operands[0].Shape != operands[1].Shape))
            return TypeProblem.NeedsEqualVectors;

        foreach (var operand in operands)
        {
            if (operand.Shape.Rank == 0 || operand.Shape.ElementCount == 0)
                return TypeProblem.NeedsArray;
        }

        if (isLogic)
        {
            result = new ExpressionType(DType.Boolean);
            return TypeProblem.None;
        }

        var isInteger = TypedKernels.HasInt32Form(operation) && AreAll(operands, DType.Int32);
        if (!isInteger)
            firstConverted = 0;
        result = new ExpressionType(isInteger || operation is Operation.ArgMin or Operation.ArgMax ? DType.Int32 : DType.Float64);
        return TypeProblem.None;
    }

    private static TypeProblem ResolveSelection(
        Operation operation, ReadOnlySpan<ExpressionType> operands, out ExpressionType result, out int firstConverted)
    {
        result = default;
        firstConverted = operands.Length;
        var (condition, whenTrue, whenFalse) = (operands[0].DType, operands[1].DType, operands[2].DType);
        if (condition != DType.Boolean)
            return TypeProblem.NeedsCondition;
        if (whenTrue != whenFalse && (whenTrue == DType.Boolean || whenFalse == DType.Boolean))
            return TypeProblem.BranchesDiffer;

        // The whole row takes one branch, so the condition has no part in the shape.
        var selectsRows = operation == Operation.If;
        if (selectsRows && operands[0].Shape.Rank != 0)
            return TypeProblem.NeedsConditionPerRow;

        if (whenTrue != whenFalse)
            firstConverted = 1;
        var dType = whenTrue == whenFalse ? whenTrue : DType.Float64;
        if (!selectsRows)
            return Broadcast(dType, operands, out result);

        return Broadcast(dType, operands[1..], out result) == TypeProblem.None ? TypeProblem.None : TypeProblem.BranchShapesDiffer;
    }

    private static TypeProblem Broadcast(DType dType, ReadOnlySpan<ExpressionType> operands, out ExpressionType result)
    {
        result = default;
        var shape = operands[0].Shape;
        foreach (var operand in operands[1..])
        {
            if (!TryBroadcast(shape, operand.Shape, out shape))
                return TypeProblem.ShapesDiffer;
        }

        result = new ExpressionType(dType, shape);
        return TypeProblem.None;
    }

    /// <summary>Combines two shapes as NumPy does: the last dimensions are aligned, and a dimension of length 1 expands.</summary>
    private static bool TryBroadcast(ArrayShape left, ArrayShape right, out ArrayShape shape)
    {
        shape = left;
        if (right.Rank == 0 || left == right)
            return true;
        if (left.Rank == 0)
        {
            shape = right;
            return true;
        }

        var rank = Math.Max(left.Rank, right.Rank);
        for (var fromEnd = 1; fromEnd <= rank; fromEnd++)
        {
            var (leftDimension, rightDimension) = (GetDimension(left, fromEnd), GetDimension(right, fromEnd));
            if (leftDimension != rightDimension && leftDimension != 1 && rightDimension != 1)
                return false;
        }

        var dimensions = new int[rank];
        for (var fromEnd = 1; fromEnd <= rank; fromEnd++)
        {
            var leftDimension = GetDimension(left, fromEnd);
            dimensions[^fromEnd] = leftDimension == 1 ? GetDimension(right, fromEnd) : leftDimension;
        }

        return ArrayShape.TryCreate(dimensions, out shape);
    }

    private static int GetDimension(ArrayShape shape, int fromEnd) => fromEnd <= shape.Rank ? shape[shape.Rank - fromEnd] : 1;

    private static ExternalFunctionVersion? FindVersion(ValueArray<ExternalFunctionVersion> versions, ReadOnlySpan<ExpressionType> operands)
    {
        ExternalFunctionVersion? convertible = null;
        var convertibleCount = 0;
        foreach (var version in versions)
        {
            if (version.Accepts(operands, convertsIntegers: false))
                return version;
            if (!version.Accepts(operands, convertsIntegers: true))
                continue;

            convertible = version;
            convertibleCount++;
        }

        return convertibleCount == 1 ? convertible : null;
    }

    private static DType GetTargetType(Operation conversion)
    {
        return conversion switch
        {
            Operation.ToInt32 => DType.Int32,
            Operation.ToBoolean => DType.Boolean,
            _ => DType.Float64
        };
    }

    private static bool AreAll(ReadOnlySpan<ExpressionType> operands, DType dType)
    {
        foreach (var operand in operands)
        {
            if (operand.DType != dType)
                return false;
        }

        return true;
    }

    private static bool HasBoolean(ReadOnlySpan<ExpressionType> operands)
    {
        foreach (var operand in operands)
        {
            if (operand.DType == DType.Boolean)
                return true;
        }

        return false;
    }

    private static string Join(ReadOnlySpan<ExpressionType> types) => string.Join(" and ", types.ToArray());

    private static string JoinInputs(IEnumerable<ExternalFunctionVersion> versions)
    {
        return string.Join(" and ", versions.Select(version => version.Inputs));
    }
}

/// <summary>Why an operation cannot calculate with its operands.</summary>
internal enum TypeProblem
{
    None,
    NeedsBooleans,
    NeedsNumbers,
    ShapesDiffer,
    NeedsEqualVectors,
    NeedsArray,
    NeedsCondition,
    NeedsConditionPerRow,
    BranchesDiffer,
    BranchShapesDiffer
}
