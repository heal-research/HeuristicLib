namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Compares values like <see cref="EqualityComparer{T}.Default"/>, but tells 0 from -0, because the sign can change a result.</summary>
internal sealed class ExactValueComparer<T> : IEqualityComparer<T>
{
    private ExactValueComparer()
    {
    }

    internal static ExactValueComparer<T> Instance { get; } = new();

    public bool Equals(T? x, T? y)
    {
        return EqualityComparer<T>.Default.Equals(x, y) && (x is not 0.0 || double.IsNegative((double)(object)x) == double.IsNegative((double)(object)y!));
    }

    public int GetHashCode(T obj) => obj is 0.0 ? BitConverter.DoubleToInt64Bits((double)(object)obj).GetHashCode() : obj?.GetHashCode() ?? 0;
}
