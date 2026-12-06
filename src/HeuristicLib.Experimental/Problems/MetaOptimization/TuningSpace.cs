using System.Diagnostics;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

/// <summary>The parameters of a prototype that a meta-optimization tunes, each named by its path, with the values it may take.</summary>
/// <remarks>
/// A real parameter occupies one position of the real part of the genotype; an integer parameter and a choice occupy one
/// position of the integer part. Decoding sets the parameters on the prototype in the order they were added, so a later
/// path can name a parameter of a configuration an earlier choice placed, provided every choice declares it.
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

    /// <summary>Tunes an integer parameter between inclusive bounds.</summary>
    /// <exception cref="ArgumentException">The path names no integer parameter, or the minimum exceeds the maximum.</exception>
    public TuningSpace<TAlgorithm> Tune(string path, int minimum, int maximum)
    {
        CheckType(path, typeof(int));
        return Add(new IntegerParameter(path, new NamedSetter(path), minimum, maximum));
    }

    /// <inheritdoc cref="Tune(string, int, int)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, int> path, int minimum, int maximum)
    {
        Resolved(path);
        return Add(new IntegerParameter(path.Text, new ComposedSetter<int>(path), minimum, maximum));
    }

    /// <summary>Tunes a real parameter between inclusive bounds.</summary>
    /// <exception cref="ArgumentException">The path names no real parameter, or the minimum exceeds the maximum.</exception>
    public TuningSpace<TAlgorithm> Tune(string path, double minimum, double maximum)
    {
        CheckType(path, typeof(double));
        return Add(new RealParameter(path, new NamedSetter(path), minimum, maximum));
    }

    /// <inheritdoc cref="Tune(string, double, double)"/>
    public TuningSpace<TAlgorithm> Tune(ParameterPath<TAlgorithm, double> path, double minimum, double maximum)
    {
        Resolved(path);
        return Add(new RealParameter(path.Text, new ComposedSetter<double>(path), minimum, maximum));
    }

    /// <summary>Tunes a parameter by choosing one of the values, such as one of several operators.</summary>
    /// <exception cref="ArgumentException">The path names no parameter, or no choice is supplied or one does not fit the parameter.</exception>
    public TuningSpace<TAlgorithm> Tune<TValue>(string path, IReadOnlyList<TValue> choices)
    {
        foreach (var choice in choices)
            Prototype.WithParameterValue(path, choice);
        return Add(new ChoiceParameter(path, new NamedSetter(path), choices.Select(choice => (object?)choice).ToValueArray()));
    }

    /// <inheritdoc cref="Tune{TValue}(string, IReadOnlyList{TValue})"/>
    public TuningSpace<TAlgorithm> Tune<TValue>(ParameterPath<TAlgorithm, TValue> path, IReadOnlyList<TValue> choices)
    {
        Resolved(path);
        return Add(new ChoiceParameter(path.Text, new ComposedSetter<TValue>(path), choices.Select(choice => (object?)choice).ToValueArray()));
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
            ParameterRange<int> { Minimum: int minimum, Maximum: int maximum } => Add(new IntegerParameter(path, setter, minimum, maximum)),
            ParameterRange<double> { Minimum: double minimum, Maximum: double maximum } => Add(new RealParameter(path, setter, minimum, maximum)),
            null => throw new ArgumentException($"'{path}' declares no range; state the bounds to tune it.", nameof(path)),
            _ => throw new ArgumentException($"'{path}' declares an open or non-numeric range; state the bounds to tune it.", nameof(path)),
        };

    private TuningSpace<TAlgorithm> Add(TunedParameter tuned)
    {
        switch (tuned)
        {
            case IntegerParameter integer:
                ArgumentOutOfRangeException.ThrowIfGreaterThan(integer.Minimum, integer.Maximum);
                break;
            case RealParameter real:
                ArgumentOutOfRangeException.ThrowIfGreaterThan(real.Minimum, real.Maximum);
                break;
            case ChoiceParameter { Choices.Count: 0 }:
                throw new ArgumentException($"Supply at least one choice for '{tuned.Path}'.", "choices");
        }
        return this with { Tuned = [.. Tuned, tuned] };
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
