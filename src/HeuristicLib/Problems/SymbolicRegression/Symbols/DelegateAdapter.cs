using System.Linq.Expressions;
using System.Numerics.Tensors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Turns a method with a checked signature into a calculation for many rows.</summary>
/// <remarks>
/// Common signatures have an adapter that is ready. For any other, one is compiled when the function is created, which takes
/// some milliseconds. In both cases, the calculation calls the method directly and without boxing.
/// </remarks>
internal static class DelegateAdapter
{
    internal static RowCalculation Create(Delegate method)
    {
        return method switch
        {
            Func<double, double> function => ForEachElement(function),
            Func<double, int> function => ForEachElement(function),
            Func<double, bool> function => ForEachElement(function),
            Func<double, double, double> function => ForEachElement(function),
            Func<double, double, bool> function => ForEachElement(function),
            Func<double, double, double, double> function => ForEachElement(function),
            Action<ReadOnlySpan<double>, Span<double>> function => values =>
                function(values[0].AsSpan<double>(), values[1].AsSpan<double>()),
            Action<ReadOnlySpan<double>, ReadOnlySpan<double>, Span<double>> function => values =>
                function(values[0].AsSpan<double>(), values[1].AsSpan<double>(), values[2].AsSpan<double>()),
            Action<ReadOnlySpan<double>, ReadOnlySpan<double>, ReadOnlySpan<double>, Span<double>> function => values =>
                function(values[0].AsSpan<double>(), values[1].AsSpan<double>(), values[2].AsSpan<double>(), values[3].AsSpan<double>()),
            _ => Compile(method)
        };
    }

    /// <param name="derivative">Returns the partial derivative for each of one, two or three numbers.</param>
    internal static RowCalculation CreateBackward(Delegate derivative)
    {
        return derivative switch
        {
            Func<double, double> partial => values => Differentiate(partial, values),
            Func<double, double, (double, double)> partials => values => Differentiate(partials, values),
            Func<double, double, double, (double, double, double)> partials => values => Differentiate(partials, values),
            _ => Create(derivative)
        };
    }

    private static RowCalculation ForEachElement<T>(Func<double, T> function)
    {
        return values =>
        {
            var x = values[0].AsSpan<double>();
            var result = values[1].AsSpan<T>();
            for (var i = 0; i < result.Length; i++)
                result[i] = function(x[i]);
        };
    }

    private static RowCalculation ForEachElement<T>(Func<double, double, T> function)
    {
        return values =>
        {
            var x = values[0].AsSpan<double>();
            var y = values[1].AsSpan<double>();
            var result = values[2].AsSpan<T>();
            for (var i = 0; i < result.Length; i++)
                result[i] = function(x[i], y[i]);
        };
    }

    private static RowCalculation ForEachElement<T>(Func<double, double, double, T> function)
    {
        return values =>
        {
            var x = values[0].AsSpan<double>();
            var y = values[1].AsSpan<double>();
            var z = values[2].AsSpan<double>();
            var result = values[3].AsSpan<T>();
            for (var i = 0; i < result.Length; i++)
                result[i] = function(x[i], y[i], z[i]);
        };
    }

    // The values are the inputs, the result, the derivative by the result and the destinations.
    private static void Differentiate(Func<double, double> partial, ReadOnlySpan<RowValues> values)
    {
        var x = values[0].AsSpan<double>();
        var upstream = values[2].AsSpan<double>();
        var dx = values[3].AsSpan<double>();
        for (var i = 0; i < upstream.Length; i++)
            dx[i] = upstream[i] * partial(x[i]);
    }

    private static void Differentiate(Func<double, double, (double, double)> partials, ReadOnlySpan<RowValues> values)
    {
        var x = values[0].AsSpan<double>();
        var y = values[1].AsSpan<double>();
        var upstream = values[3].AsSpan<double>();
        var dx = values[4].AsSpan<double>();
        var dy = values[5].AsSpan<double>();
        for (var i = 0; i < upstream.Length; i++)
        {
            var (byX, byY) = partials(x[i], y[i]);
            dx[i] = upstream[i] * byX;
            dy[i] = upstream[i] * byY;
        }
    }

    private static void Differentiate(Func<double, double, double, (double, double, double)> partials, ReadOnlySpan<RowValues> values)
    {
        var x = values[0].AsSpan<double>();
        var y = values[1].AsSpan<double>();
        var z = values[2].AsSpan<double>();
        var upstream = values[4].AsSpan<double>();
        var dx = values[5].AsSpan<double>();
        var dy = values[6].AsSpan<double>();
        var dz = values[7].AsSpan<double>();
        for (var i = 0; i < upstream.Length; i++)
        {
            var (byX, byY, byZ) = partials(x[i], y[i], z[i]);
            dx[i] = upstream[i] * byX;
            dy[i] = upstream[i] * byY;
            dz[i] = upstream[i] * byZ;
        }
    }

    private static RowCalculation Compile(Delegate method)
    {
        var signature = new DelegateSignature(method);
        var values = Expression.Parameter(typeof(ReadOnlySpan<RowValues>));
        Expression call = signature.IsForNumbers
            ? CallForEachElement(method, signature, values)
            : Expression.Invoke(Expression.Constant(method), signature.Parameters.Select((type, i) => GetView(GetValue(values, i), type)));
        return Expression.Lambda<RowCalculation>(call, values).Compile();
    }

    // An expression cannot call the indexer of a span, because it returns a reference.
    private static RowValues GetValue(ReadOnlySpan<RowValues> values, int index) => values[index];

    private static MethodCallExpression GetValue(ParameterExpression values, int index)
    {
        return Expression.Call(typeof(DelegateAdapter), nameof(GetValue), typeArguments: null, values, Expression.Constant(index));
    }

    private static MethodCallExpression GetView(Expression value, Type type)
    {
        var definition = type.GetGenericTypeDefinition();
        var name = nameof(RowValues.AsSpan);
        if (definition == typeof(ReadOnlySpan<>))
            name = nameof(RowValues.AsReadOnlySpan);
        else if (definition == typeof(TensorSpan<>))
            name = nameof(RowValues.AsTensorSpan);
        else if (definition == typeof(ReadOnlyTensorSpan<>))
            name = nameof(RowValues.AsReadOnlyTensorSpan);

        return Expression.Call(value, name, type.GetGenericArguments());
    }

    // Reads and writes the arrays of the values, for the same reason as above.
    private static BlockExpression CallForEachElement(Delegate method, DelegateSignature signature, ParameterExpression values)
    {
        var index = Expression.Variable(typeof(int));
        var count = Expression.Variable(typeof(int));
        List<ParameterExpression> variables = [index, count];
        List<Expression> body = [Expression.Assign(count, Expression.Property(GetValue(values, 0), nameof(RowValues.ElementCount)))];
        var elements = signature.Inputs.Add(signature.Result).Select(CreateElementAccess).ToArray();

        var end = Expression.Label();
        var step = Expression.Block(
            Expression.Assign(elements[^1], Expression.Invoke(Expression.Constant(method), elements[..^1])),
            Expression.PreIncrementAssign(index));
        body.Add(Expression.Loop(Expression.IfThenElse(Expression.LessThan(index, count), step, Expression.Break(end)), end));
        return Expression.Block(variables, body);

        Expression CreateElementAccess(Type type, int position)
        {
            var array = Expression.Variable(type.MakeArrayType());
            var start = Expression.Variable(typeof(int));
            variables.AddRange([array, start]);
            var rows = GetValue(values, position);
            body.Add(Expression.Assign(array, Expression.Convert(Expression.Property(rows, nameof(RowValues.Elements)), array.Type)));
            body.Add(Expression.Assign(start, Expression.Property(rows, nameof(RowValues.Start))));
            return Expression.ArrayAccess(array, Expression.Add(start, index));
        }
    }
}
