using System.Diagnostics;
using System.Globalization;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

/// <summary>The parameters of a prototype that a meta-optimization tunes, each named by its path, with the values it may take.</summary>
/// <remarks>
/// <para>
/// A real parameter occupies one position of the real part of the genotype; an integer parameter and a choice occupy one
/// position of the integer part.
/// </para>
/// <para>
/// Each path must name a parameter of the prototype when it is added. Decoding sets the parameters on the prototype in the
/// order they were added, so a later path sets the parameter on the configuration an earlier choice placed. To tune a
/// parameter of the chosen configurations, let the prototype hold one of them and let every choice declare the parameter.
/// </para>
/// </remarks>
public sealed record TuningSpace<TAlgorithm>
    where TAlgorithm : class, IConfigurationNode
{
    private ValueArray<TunedParameter> Tuned { get; init; }

    internal TuningSpace(TAlgorithm prototype)
    {
        Prototype = prototype;
    }

    /// <summary>The configuration on which decoding sets the tuned parameters.</summary>
    public TAlgorithm Prototype { get; }

    /// <summary>The tuned paths in the order decoding sets them.</summary>
    public ValueArray<string> Paths => Tuned.Select(tuned => tuned.Path).ToValueArray();

    /// <summary>Tunes a numeric parameter within the range its descriptor declares.</summary>
    /// <exception cref="ArgumentException">The path names no parameter, or the parameter declares no bounded integer or real range.</exception>
    public TuningSpace<TAlgorithm> Tune(string path) => TuneDeclared(path, Prototype.GetParameter(path), new NamedSetter(path));

    /// <inheritdoc cref="Tune(string)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, int> path) => TuneDeclared(path.Text, Resolved(path), new ComposedSetter<int>(path));

    /// <inheritdoc cref="Tune(string)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, double> path) => TuneDeclared(path.Text, Resolved(path), new ComposedSetter<double>(path));

    /// <inheritdoc cref="Tune(string)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, int?> path) => TuneDeclared(path.Text, Resolved(path), new ComposedSetter<int?>(path));

    /// <inheritdoc cref="Tune(string)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, double?> path) => TuneDeclared(path.Text, Resolved(path), new ComposedSetter<double?>(path));

    /// <summary>Tunes an integer parameter between inclusive bounds.</summary>
    /// <exception cref="ArgumentException">The path names no integer parameter.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The minimum exceeds the maximum.</exception>
    public TuningSpace<TAlgorithm> Tune(string path, int minimum, int maximum)
    {
        CheckType(path, typeof(int));
        return Add(Bounded(path, new NamedSetter(path), minimum, maximum));
    }

    /// <inheritdoc cref="Tune(string, int, int)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, int> path, int minimum, int maximum)
    {
        Resolved(path);
        return Add(Bounded(path.Text, new ComposedSetter<int>(path), minimum, maximum));
    }

    /// <inheritdoc cref="Tune(string, int, int)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, int?> path, int minimum, int maximum)
    {
        Resolved(path);
        return Add(Bounded(path.Text, new ComposedSetter<int?>(path), minimum, maximum));
    }

    /// <summary>Tunes a real parameter between inclusive bounds.</summary>
    /// <exception cref="ArgumentException">The path names no real parameter, or a bound is NaN.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The minimum exceeds the maximum.</exception>
    public TuningSpace<TAlgorithm> Tune(string path, double minimum, double maximum)
    {
        CheckType(path, typeof(double));
        return Add(Bounded(path, new NamedSetter(path), minimum, maximum));
    }

    /// <inheritdoc cref="Tune(string, double, double)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, double> path, double minimum, double maximum)
    {
        Resolved(path);
        return Add(Bounded(path.Text, new ComposedSetter<double>(path), minimum, maximum));
    }

    /// <inheritdoc cref="Tune(string, double, double)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, double?> path, double minimum, double maximum)
    {
        Resolved(path);
        return Add(Bounded(path.Text, new ComposedSetter<double?>(path), minimum, maximum));
    }

    /// <summary>Tunes a parameter by choosing one of the values, such as one of several operators.</summary>
    /// <exception cref="ArgumentException">The path names no parameter, or no choice is supplied or one does not fit the parameter.</exception>
    public TuningSpace<TAlgorithm> Tune<TValue>(string path, IReadOnlyList<TValue> choices)
    {
        foreach (var choice in choices)
            Prototype.WithParameterValue(path, choice);
        return Add(Chosen(path, new NamedSetter(path), choices));
    }

    /// <inheritdoc cref="Tune{TValue}(string, IReadOnlyList{TValue})"/>
    public TuningSpace<TAlgorithm> Tune<TValue>(ParameterPath<TAlgorithm, TValue> path, IReadOnlyList<TValue> choices)
    {
        Resolved(path);
        return Add(Chosen(path.Text, new ComposedSetter<TValue>(path), choices));
    }

    /// <summary>The meta-optimization search space: one real position per real parameter and one integer position per integer parameter or choice.</summary>
    public CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> SearchSpace
    {
        get
        {
            var reals = Tuned.OfType<RealParameter>().ToArray();
            var integers = Tuned.Where(tuned => tuned is not RealParameter).Select(tuned => tuned.IntegerBounds).ToArray();
            var real = new BoundedRealVectorSearchSpace(reals.Length,
                new RealVector(reals.Select(tuned => tuned.Minimum)), new RealVector(reals.Select(tuned => tuned.Maximum)));
            var integer = new IntegerVectorSearchSpace(integers.Length,
                new IntegerVector(integers.Select(bounds => bounds.Minimum)), new IntegerVector(integers.Select(bounds => bounds.Maximum)));
            return real.CombinedWith<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>(integer);
        }
    }

    /// <summary>Returns the prototype with each tuned parameter set to the value the genotype encodes.</summary>
    /// <exception cref="ArgumentException">A path does not resolve after an earlier choice replaced a configuration on it.</exception>
    public TAlgorithm Decode(CompositeGenotype<RealVector, IntegerVector> genotype)
    {
        var algorithm = Prototype;
        var real = 0;
        var integer = 0;
        foreach (var tuned in Tuned)
        {
            object? value = tuned switch
            {
                RealParameter => genotype.Part1[real++],
                IntegerParameter => genotype.Part2[integer++],
                ChoiceParameter choice => choice.Choices[genotype.Part2[integer++]],
                _ => throw new UnreachableException(),
            };
            algorithm = tuned.Setter.Apply(algorithm, value);
        }
        return algorithm;
    }

    private TuningSpace<TAlgorithm> TuneDeclared(string path, IParameter parameter, Setter setter) =>
        parameter.Range switch
        {
            ParameterRange<int> { Minimum: int minimum, Maximum: int maximum } => Add(Bounded(path, setter, minimum, maximum)),
            ParameterRange<double> { Minimum: double minimum, Maximum: double maximum } => Add(Bounded(path, setter, minimum, maximum)),
            null => throw new ArgumentException($"'{path}' declares no range; state the bounds to tune it.", nameof(path)),
            _ => throw new ArgumentException($"'{path}' declares an open or non-numeric range; state the bounds to tune it.", nameof(path)),
        };

    private TuningSpace<TAlgorithm> Add(TunedParameter tuned) => this with { Tuned = [.. Tuned, tuned] };

    private static IntegerParameter Bounded(string path, Setter setter, int minimum, int maximum)
    {
        if (minimum > maximum)
            throw new ArgumentOutOfRangeException(nameof(minimum), minimum, string.Create(CultureInfo.InvariantCulture, $"The minimum for '{path}' must not exceed the maximum {maximum}."));
        return new(path, setter, minimum, maximum);
    }

    private static RealParameter Bounded(string path, Setter setter, double minimum, double maximum)
    {
        if (double.IsNaN(minimum) || double.IsNaN(maximum))
            throw new ArgumentException($"The bounds for '{path}' must not be NaN.", double.IsNaN(minimum) ? nameof(minimum) : nameof(maximum));
        if (minimum > maximum)
            throw new ArgumentOutOfRangeException(nameof(minimum), minimum, string.Create(CultureInfo.InvariantCulture, $"The minimum for '{path}' must not exceed the maximum {maximum}."));
        return new(path, setter, minimum, maximum);
    }

    private static ChoiceParameter Chosen<TValue>(string path, Setter setter, IReadOnlyList<TValue> choices)
    {
        if (choices.Count == 0)
            throw new ArgumentException($"Supply at least one choice for '{path}'.", nameof(choices));
        return new(path, setter, choices.Select(choice => (object?)choice).ToValueArray());
    }

    // Reads the path on the prototype, which reports a slot that does not hold the configuration the path expects.
    private IParameter Resolved<TValue>(ParameterPath<TAlgorithm, TValue> path)
    {
        Prototype.GetParameterValue(path);
        return path.Parameter;
    }

    private void CheckType(string path, Type numeric)
    {
        var declared = Prototype.GetParameter(path).ValueType;
        if ((Nullable.GetUnderlyingType(declared) ?? declared) != numeric)
            throw new ArgumentException($"'{path}' is declared as {declared.Name}; state bounds of that type to tune it.", nameof(path));
    }

    // Sets a decoded value by string path or by composed path.
    private abstract record Setter
    {
        internal abstract TAlgorithm Apply(TAlgorithm algorithm, object? value);
    }

    private sealed record NamedSetter(string Path) : Setter
    {
        internal override TAlgorithm Apply(TAlgorithm algorithm, object? value) => algorithm.WithParameterValue(Path, value);
    }

    private sealed record ComposedSetter<TValue>(ParameterPath<TAlgorithm, TValue> Path) : Setter
    {
        internal override TAlgorithm Apply(TAlgorithm algorithm, object? value) => algorithm.WithParameterValue(Path, (TValue)value!);
    }

    private abstract record TunedParameter(string Path, Setter Setter)
    {
        internal virtual (int Minimum, int Maximum) IntegerBounds => throw new UnreachableException();
    }

    private sealed record RealParameter(string Path, Setter Setter, double Minimum, double Maximum) : TunedParameter(Path, Setter);

    private sealed record IntegerParameter(string Path, Setter Setter, int Minimum, int Maximum) : TunedParameter(Path, Setter)
    {
        internal override (int Minimum, int Maximum) IntegerBounds => (Minimum, Maximum);
    }

    private sealed record ChoiceParameter(string Path, Setter Setter, ValueArray<object?> Choices) : TunedParameter(Path, Setter)
    {
        internal override (int Minimum, int Maximum) IntegerBounds => (0, Choices.Count - 1);
    }
}

/// <summary>Starts tuning spaces.</summary>
public static class TuningSpace
{
    /// <summary>Starts a tuning space that tunes nothing yet on the prototype.</summary>
    public static TuningSpace<TAlgorithm> For<TAlgorithm>(TAlgorithm prototype)
        where TAlgorithm : class, IConfigurationNode => new(prototype);
}
