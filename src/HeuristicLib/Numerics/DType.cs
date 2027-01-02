namespace HEAL.HeuristicLib.Numerics;

/// <summary>The types that the elements of a data column can have.</summary>
/// <remarks>
/// They are <see cref="double"/>, <see cref="float"/>, <see cref="decimal"/>, <see cref="int"/>, <see cref="long"/>,
/// <see cref="bool"/>, <see cref="string"/> and <see cref="System.DateTime"/>, in this order. <see cref="Category"/> has no
/// C# type of its own.
/// </remarks>
public enum DType
{
    Float64,
    Float32,
    Decimal,
    Int32,
    Int64,
    Boolean,
    String,
    DateTime,

    /// <summary>One of a fixed list of names. Nothing calculates with it.</summary>
    Category
}

public static class DTypeExtensions
{
    extension(DType)
    {
        /// <summary>Returns the entry for <typeparamref name="T"/>, such as <see cref="DType.Float64"/> for <see cref="double"/>.</summary>
        /// <exception cref="NotSupportedException">The list does not contain <typeparamref name="T"/>.</exception>
        public static DType Of<T>()
        {
            return Find<T>() ?? throw new NotSupportedException(
                $"{typeof(T).Name} is not an element type. Use one of {string.Join(", ", TypedNames)}.");
        }

        /// <summary>Whether the list contains <typeparamref name="T"/>, so that a column can hold it.</summary>
        public static bool IsSupported<T>() => Find<T>() is not null;
    }

    private static IEnumerable<string> TypedNames => Enum.GetNames<DType>().Where(name => name != nameof(DType.Category));

    private static DType? Find<T>()
    {
        if (typeof(T) == typeof(double))
            return DType.Float64;
        if (typeof(T) == typeof(float))
            return DType.Float32;
        if (typeof(T) == typeof(decimal))
            return DType.Decimal;
        if (typeof(T) == typeof(int))
            return DType.Int32;
        if (typeof(T) == typeof(long))
            return DType.Int64;
        if (typeof(T) == typeof(bool))
            return DType.Boolean;
        if (typeof(T) == typeof(string))
            return DType.String;
        if (typeof(T) == typeof(DateTime))
            return DType.DateTime;

        return null;
    }
}
