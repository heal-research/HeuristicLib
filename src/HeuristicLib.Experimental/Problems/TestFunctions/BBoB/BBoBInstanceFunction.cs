using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions.BBoB;

/// <summary>
/// One instance of a BBOB function with COCO's transformations applied.
/// </summary>
/// <remarks>
/// The function number, instance and dimension determine the evaluation, so equality ignores the delegate.
/// </remarks>
internal sealed record BBoBInstanceFunction : BBoBFunction
{
    private readonly Func<RealVector, double> evaluate;

    /// <param name="function">The number of the function, from 1 to 24.</param>
    /// <param name="instance">The number of the instance.</param>
    /// <param name="evaluate">Evaluates a solution with finite coordinates.</param>
    public BBoBInstanceFunction(int function, int instance, Func<RealVector, double> evaluate)
    {
        Function = function;
        Instance = instance;
        this.evaluate = evaluate;
    }

    public int Function { get; }
    public int Instance { get; }

    public override double Evaluate(RealVector solution)
    {
        if (solution.Count != Dimension)
        {
            throw new ArgumentException(
                $"Expected a vector of length {Dimension}, but received length {solution.Count}.",
                nameof(solution));
        }

        // As in COCO, an infinite coordinate makes the value +inf, and otherwise a NaN coordinate makes it NaN.
        var hasNaN = false;
        for (var i = 0; i < solution.Count; i++)
        {
            var v = solution[i];
            if (double.IsInfinity(v))
                return double.PositiveInfinity;
            if (double.IsNaN(v))
                hasNaN = true;
        }

        if (hasNaN)
            return double.NaN;

        // A transformation of a large finite coordinate can overflow, and the next one can turn the infinity into NaN.
        var value = evaluate(solution);
        return double.IsNaN(value) ? double.PositiveInfinity : value;
    }

    public bool Equals(BBoBInstanceFunction? other) =>
        base.Equals(other) && Function == other.Function && Instance == other.Instance;

    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Function, Instance);
}
