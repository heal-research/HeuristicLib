namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Places the quality an offspring has to beat between the qualities of its two parents: 0 is the worse parent and 1 the
/// better one.
/// </summary>
/// <remarks>
/// A number converts to a fixed factor. Derive from this record for a schedule of your own. It is a configuration value,
/// so it holds no run data and returns the same factor for the same arguments.
/// <para>
/// Factors outside <c>[0, 1]</c> continue the same line. Above one, an offspring has to beat the better parent by a
/// margin. Below zero, it may be somewhat worse than the worse parent. No offspring of unequal parents beats
/// <c>NaN</c>.
/// </para>
/// </remarks>
public abstract record ComparisonFactor
{
    /// <summary>Whether <see cref="GetValue"/> needs the generation count, so that an algorithm without a generation limit cannot use this factor.</summary>
    public virtual bool RequiresGenerationLimit => false;

    /// <summary>Returns the factor for one generation of offspring.</summary>
    /// <param name="generation">The zero-based index of the generation. The initial population is not counted.</param>
    /// <param name="generationCount">The number of generations the algorithm is limited to, or null without a limit.</param>
    public abstract double GetValue(int generation, int? generationCount);

    public static ComparisonFactor Fixed(double value) => new FixedFactor(value);

    /// <summary>Changes the factor in equal steps from the first to the last generation and then keeps the end value.</summary>
    /// <param name="start">The factor of the first generation.</param>
    /// <param name="end">The factor of the last generation and every later one.</param>
    /// <param name="generations">
    /// The number of generations the change takes. When omitted, it takes all generations of the algorithm, which then
    /// needs a generation limit. One generation or less uses the end value from the start.
    /// </param>
    public static ComparisonFactor Linear(double start, double end, int? generations = null) => new LinearFactor(start, end, generations);

    public static implicit operator ComparisonFactor(double value) => Fixed(value);

    private sealed record FixedFactor(double Value) : ComparisonFactor
    {
        public override double GetValue(int generation, int? generationCount) => Value;
    }

    private sealed record LinearFactor(double Start, double End, int? Generations) : ComparisonFactor
    {
        // Equal ends leave nothing to schedule.
        public override bool RequiresGenerationLimit => Generations is null && !Start.Equals(End);

        public override double GetValue(int generation, int? generationCount)
        {
            if (Start.Equals(End))
                return End;

            var count = Generations ?? generationCount ?? throw new ArgumentNullException(nameof(generationCount), "A linear comparison factor without its own number of generations needs the algorithm's.");
            return count <= 1 ? End : double.Lerp(Start, End, Math.Min(generation / (count - 1.0), 1));
        }
    }
}
