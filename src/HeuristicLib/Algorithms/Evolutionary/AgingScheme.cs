using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Sets how the age limits of an <see cref="AlpsGeneticAlgorithm{TCandidate}"/> grow from layer to layer.</summary>
/// <remarks>
/// Derive from this record for a scheme of your own. It is a configuration value, so it holds no run data and returns the
/// same limit for the same layer.
/// </remarks>
public abstract record AgingScheme : IConfigurationNode
{
    /// <summary>Returns the maximum age in a layer for an age gap of one. The algorithm multiplies it by its age gap.</summary>
    /// <param name="layer">The zero-based index of the layer. The oldest layer has no limit, so the algorithm does not ask for it.</param>
    /// <remarks>
    /// The expected limits start at one and increase with every layer. The bottom layer is reseeded after one age gap, so
    /// with a first limit above one it is replaced before there is a second layer to keep its best candidates.
    /// </remarks>
    public abstract double GetAgeLimit(int layer);

    /// <inheritdoc/>
    public virtual IReadOnlyList<IParameter> GetParameters() => [];

    /// <inheritdoc cref="LinearAgingScheme"/>
    public static AgingScheme Linear { get; } = new LinearAgingScheme();

    /// <inheritdoc cref="FibonacciAgingScheme"/>
    public static AgingScheme Fibonacci { get; } = new FibonacciAgingScheme();

    /// <inheritdoc cref="PolynomialAgingScheme"/>
    public static AgingScheme Polynomial { get; } = new PolynomialAgingScheme();

    /// <inheritdoc cref="ExponentialAgingScheme"/>
    public static AgingScheme Exponential { get; } = new ExponentialAgingScheme();
}

/// <summary>Age limits of 1, 2, 3, 4, 5, 6 and so on, times the age gap.</summary>
[Configuration("LinearAgingScheme")]
public sealed record LinearAgingScheme : AgingScheme
{
    public override double GetAgeLimit(int layer) => layer + 1.0;
}

/// <summary>Age limits of 1, 2, 3, 5, 8, 13 and so on, times the age gap.</summary>
[Configuration("FibonacciAgingScheme")]
public sealed record FibonacciAgingScheme : AgingScheme
{
    public override double GetAgeLimit(int layer)
    {
        var (limit, next) = (1.0, 2.0);
        for (var i = 0; i < layer; i++)
            (limit, next) = (next, limit + next);

        return limit;
    }
}

/// <summary>Age limits of 1, 2, 4, 9, 16, 25 and so on, the squares from the third layer on, times the age gap.</summary>
[Configuration("PolynomialAgingScheme")]
public sealed record PolynomialAgingScheme : AgingScheme
{
    public override double GetAgeLimit(int layer) => layer < 2 ? layer + 1 : (double)layer * layer;
}

/// <summary>Age limits of 1, 2, 4, 8, 16, 32 and so on, times the age gap.</summary>
[Configuration("ExponentialAgingScheme")]
public sealed record ExponentialAgingScheme : AgingScheme
{
    public override double GetAgeLimit(int layer) => Math.Pow(2, layer);
}
