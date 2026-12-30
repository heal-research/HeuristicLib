namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Compares values like <see cref="EqualityComparer{T}.Default"/>, but tells 0 from -0, because the sign can change a result.</summary>
internal sealed class ExactValueComparer<T> : IEqualityComparer<T>
{
    private ExactValueComparer()
    {
    }

    internal static ExactValueComparer<T> Instance { get; } = new();

    public bool Equals(T? x, T? y) => EqualityComparer<T>.Default.Equals(x, y) && IsNegativeZero(x) == IsNegativeZero(y);

    public int GetHashCode(T obj) => IsNegativeZero(obj) ? int.MinValue : obj?.GetHashCode() ?? 0;

    private static bool IsNegativeZero(T? value) => value is double number && number == 0.0 && double.IsNegative(number);
}
