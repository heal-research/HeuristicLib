using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Places the quality an offspring has to beat between the qualities of its two parents: 0 is the worse parent and 1 the
/// better one.
/// </summary>
/// <remarks>
/// A number converts to a <see cref="FixedComparisonFactor"/>. Derive from this record for a schedule of your own. It is
/// a configuration value, so it holds no run data and returns the same factor for the same arguments.
/// <para>
/// Factors outside <c>[0, 1]</c> continue the same line. Above one, an offspring has to beat the better parent by a
/// margin. Below zero, it may be somewhat worse than the worse parent. No offspring of unequal parents beats
/// <c>NaN</c>.
/// </para>
/// </remarks>
public abstract record ComparisonFactor : IConfigurationNode
{
    /// <summary>Whether <see cref="GetValue"/> requires an offspring generation limit.</summary>
    public virtual bool RequiresGenerationLimit => false;

    /// <summary>Returns the factor for one generation of offspring.</summary>
    /// <param name="generation">The zero-based index of the generation. The initial population is not counted.</param>
    /// <param name="maximumOffspringGenerations">
    /// The maximum number of offspring generations, excluding the initial population, or <c>null</c> without a limit.
    /// </param>
    public abstract double GetValue(int generation, int? maximumOffspringGenerations);

    /// <inheritdoc/>
    public virtual IReadOnlyList<IParameter> GetParameters() => [];

    public static implicit operator ComparisonFactor(double value) => new FixedComparisonFactor(value);
}

/// <summary>Uses the same factor in every generation.</summary>
/// <param name="Value">The factor of every generation, expected in <c>[0, 1]</c>.</param>
[Configuration("FixedComparisonFactor")]
public sealed record FixedComparisonFactor(double Value) : ComparisonFactor
{
    public static Parameter<FixedComparisonFactor, double> ValueParameter { get; } =
        new(nameof(Value), static factor => factor.Value, static (factor, value) => factor with { Value = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ValueParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override double GetValue(int generation, int? maximumOffspringGenerations) => Value;
}

/// <summary>Changes the factor in equal steps from the first to the last generation and then keeps the end value.</summary>
/// <param name="Start">The factor of the first generation, expected in <c>[0, 1]</c>.</param>
/// <param name="End">The factor of the last generation and every later one, expected in <c>[0, 1]</c>.</param>
/// <param name="Generations">
/// The number of generations the change takes, expected to be positive. With <see langword="null"/>, it takes all
/// generations of offspring the algorithm is limited to, so the algorithm needs a generation limit. One generation or
/// less uses the end value from the start.
/// </param>
[Configuration("LinearComparisonFactor")]
public sealed record LinearComparisonFactor(double Start, double End, int? Generations = null) : ComparisonFactor
{
    public static Parameter<LinearComparisonFactor, double> StartParameter { get; } =
        new(nameof(Start), static factor => factor.Start, static (factor, value) => factor with { Start = value });

    public static Parameter<LinearComparisonFactor, double> EndParameter { get; } =
        new(nameof(End), static factor => factor.End, static (factor, value) => factor with { End = value });

    public static Parameter<LinearComparisonFactor, int?> GenerationsParameter { get; } =
        new(nameof(Generations), static factor => factor.Generations, static (factor, value) => factor with { Generations = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [StartParameter, EndParameter, GenerationsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    // Equal ends leave nothing to schedule.
#pragma warning disable S1244 // exact comparison is the intended semantics here
    public override bool RequiresGenerationLimit => Generations is null && !Start.Equals(End);
#pragma warning restore S1244

    public override double GetValue(int generation, int? maximumOffspringGenerations)
    {
#pragma warning disable S1244 // exact comparison is the intended semantics here
        if (Start.Equals(End))
#pragma warning restore S1244
            return End;

        var count = Generations ?? maximumOffspringGenerations ??
            throw new ArgumentNullException(nameof(maximumOffspringGenerations), "A linear comparison factor without its own number of generations needs the algorithm's.");
        // Comparing before subtracting keeps int.MinValue from wrapping around to a long ramp.
        if (count <= 1 || generation >= count - 1)
            return End;

        // The ends are returned as given, because interpolating an infinite end is NaN at the other one.
        return generation <= 0 ? Start : double.Lerp(Start, End, generation / (double)(count - 1));
    }
}
