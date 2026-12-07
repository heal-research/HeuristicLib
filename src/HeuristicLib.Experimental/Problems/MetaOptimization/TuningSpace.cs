using System.Diagnostics;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

/// <summary>The parameters of a prototype that a meta-optimization tunes, each named by its path, with the values it may take.</summary>
/// <remarks>
/// <para>
/// Each tuned parameter occupies one position of the genotype. Real intervals and logarithmic scales use its real part;
/// integer intervals and listed values use its integer part.
/// </para>
/// <para>
/// Each path must name a parameter of the prototype when it is added. Decoding sets the parameters on the prototype in the
/// order they were added, so a later path sets the parameter on the configuration an earlier choice placed. Add the
/// choice of a configuration before the parameters inside it, because a later choice discards what was set there. To tune
/// a parameter of the chosen configurations, let the prototype hold one of them and let every choice declare the parameter.
/// </para>
/// </remarks>
public sealed record TuningSpace<TAlgorithm>
    where TAlgorithm : class, IConfigurationNode
{
    private readonly ValueArray<TunedParameter> tunedParameters;

    // Each tuned parameter is added once, so the search space is built when the list changes rather than on every read.
    private ValueArray<TunedParameter> Tuned
    {
        get => tunedParameters;
        init
        {
            tunedParameters = value;
            SearchSpace = CreateSearchSpace(value);
        }
    }

    internal TuningSpace(TAlgorithm prototype)
    {
        Prototype = prototype;
        tunedParameters = [];
        SearchSpace = CreateSearchSpace(tunedParameters);
    }

    /// <summary>The configuration on which decoding sets the tuned parameters.</summary>
    public TAlgorithm Prototype { get; }

    /// <summary>The tuned paths in the order decoding sets them.</summary>
    public ValueArray<string> Paths => Tuned.Select(tuned => tuned.Path).ToValueArray();

    /// <summary>Tunes the parameter the path names over the values.</summary>
    /// <remarks>
    /// Bounds must be of the declared type, or of its underlying type for a nullable parameter. A <see cref="CountOrFraction"/>
    /// parameter takes integer bounds as counts and real bounds as fractions. Listed values may be any that
    /// <c>WithParameterValue</c> accepts for the path, such as integers for a real parameter.
    /// </remarks>
    /// <exception cref="ArgumentException">The path names no parameter of the prototype, or the values do not fit it.</exception>
    public TuningSpace<TAlgorithm> Tune<TValue>(string path, TuningValues<TValue> values)
    {
        if (values.Choices.Count == 0)
            CheckType(path, typeof(TValue));
        foreach (var choice in values.Choices)
            Prototype.WithParameterValue(path, choice);
        return Add(path, new NamedSetter<TAlgorithm>(path), values);
    }

    /// <summary>The meta-optimization search space, with one position per tuned parameter in its real or integer part.</summary>
    public CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> SearchSpace { get; private init; }

    /// <summary>Returns the prototype with each tuned parameter set to the value the genotype encodes.</summary>
    /// <exception cref="ArgumentException">A path does not resolve after an earlier choice replaced a configuration on it.</exception>
    public TAlgorithm Decode(CompositeGenotype<RealVector, IntegerVector> genotype)
    {
        var algorithm = Prototype;
        var real = 0;
        var integer = 0;
        foreach (var tuned in Tuned)
        {
            var value = tuned.Values.Position switch
            {
                RealPosition position => position.Decode(genotype.Part1[real++]),
                IntegerPosition position => position.Decode(genotype.Part2[integer++]),
                _ => throw new UnreachableException(),
            };
            algorithm = tuned.Setter.Apply(algorithm, value);
        }
        return algorithm;
    }

    internal TuningSpace<TAlgorithm> Add(string path, TuningSetter<TAlgorithm> setter, ITuningValues values) =>
        this with { Tuned = [.. Tuned, new TunedParameter(path, setter, values)] };

    private static CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> CreateSearchSpace(ValueArray<TunedParameter> tuned)
    {
        var positions = tuned.Select(parameter => parameter.Values.Position).ToArray();
        var reals = positions.OfType<RealPosition>().ToArray();
        var integers = positions.OfType<IntegerPosition>().ToArray();
        var real = new BoundedRealVectorSearchSpace(reals.Length,
            new RealVector(reals.Select(position => position.Minimum)), new RealVector(reals.Select(position => position.Maximum)));
        var integer = new IntegerVectorSearchSpace(integers.Length,
            new IntegerVector(integers.Select(position => position.Minimum)), new IntegerVector(integers.Select(position => position.Maximum)));
        return real.CombinedWith<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>(integer);
    }

    private void CheckType(string path, Type numeric)
    {
        var declared = Prototype.GetParameter(path).ValueType;
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (type == numeric || type == typeof(CountOrFraction))
            return;
        throw new ArgumentException(type == typeof(int) || type == typeof(double)
            ? $"'{path}' is declared as {type.Name}; state bounds of that type to tune it."
            : $"'{path}' is declared as neither an integer nor a real number; list its values with TuningValues.OneOf to tune it.", nameof(path));
    }

    private sealed record TunedParameter(string Path, TuningSetter<TAlgorithm> Setter, ITuningValues Values);
}

/// <summary>Starts tuning spaces.</summary>
public static class TuningSpace
{
    /// <summary>Starts a tuning space that tunes nothing yet on the prototype.</summary>
    public static TuningSpace<TAlgorithm> For<TAlgorithm>(TAlgorithm prototype)
        where TAlgorithm : class, IConfigurationNode => new(prototype);

    /// <summary>Tunes the parameter over the values. The descriptor may be declared on an ancestor type of the prototype.</summary>
    /// <exception cref="ArgumentException">The prototype does not declare the descriptor.</exception>
    public static TuningSpace<TAlgorithm> Tune<TAlgorithm, TOwner, TValue>(
        this TuningSpace<TAlgorithm> space, IParameter<TOwner, TValue> parameter, TuningValues<TValue> values)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
    {
        RequireDeclared(space.Prototype, parameter);
        return space.Add(parameter.Name, new DescriptorSetter<TAlgorithm, TOwner, TValue>(parameter), values);
    }

    /// <inheritdoc cref="Tune{TAlgorithm, TOwner, TValue}(TuningSpace{TAlgorithm}, IParameter{TOwner, TValue}, TuningValues{TValue})"/>
    public static TuningSpace<TAlgorithm> Tune<TAlgorithm, TOwner, TValue>(
        this TuningSpace<TAlgorithm> space, IParameter<TOwner, TValue?> parameter, TuningValues<TValue> values)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
        where TValue : struct
    {
        RequireDeclared(space.Prototype, parameter);
        return space.Add(parameter.Name, new DescriptorSetter<TAlgorithm, TOwner, TValue?>(parameter), values);
    }

    /// <summary>Tunes the parameter a composed path names over the values, such as a setting of a child configuration.</summary>
    /// <exception cref="ArgumentException">The path does not resolve against the prototype.</exception>
    public static TuningSpace<TAlgorithm> Tune<TAlgorithm, TOwner, TValue>(
        this TuningSpace<TAlgorithm> space, ParameterPath<TOwner, TValue> path, TuningValues<TValue> values)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
    {
        // Reading the path reports a slot that does not hold the configuration the path expects.
        space.Prototype.GetParameterValue(path);
        return space.Add(path.Text, new PathSetter<TAlgorithm, TOwner, TValue>(path), values);
    }

    /// <inheritdoc cref="Tune{TAlgorithm, TOwner, TValue}(TuningSpace{TAlgorithm}, ParameterPath{TOwner, TValue}, TuningValues{TValue})"/>
    public static TuningSpace<TAlgorithm> Tune<TAlgorithm, TOwner, TValue>(
        this TuningSpace<TAlgorithm> space, ParameterPath<TOwner, TValue?> path, TuningValues<TValue> values)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
        where TValue : struct
    {
        space.Prototype.GetParameterValue(path);
        return space.Add(path.Text, new PathSetter<TAlgorithm, TOwner, TValue?>(path), values);
    }

    // A descriptor matches by identity, as a composed path does, so that Paths names a parameter the prototype resolves.
    private static void RequireDeclared(IConfigurationNode prototype, IParameter parameter)
    {
        if (!prototype.GetParameters().Any(declared => ReferenceEquals(declared, parameter)))
            throw new ArgumentException($"{prototype.GetType().Name} does not declare the {parameter.Name} descriptor, so it cannot be tuned on this prototype.", nameof(parameter));
    }
}

// Sets a decoded value by string path, by descriptor or by composed path.
internal abstract record TuningSetter<TAlgorithm>
    where TAlgorithm : class, IConfigurationNode
{
    internal abstract TAlgorithm Apply(TAlgorithm algorithm, object? value);
}

internal sealed record NamedSetter<TAlgorithm>(string Path) : TuningSetter<TAlgorithm>
    where TAlgorithm : class, IConfigurationNode
{
    internal override TAlgorithm Apply(TAlgorithm algorithm, object? value) => algorithm.WithParameterValue(Path, value);
}

internal sealed record DescriptorSetter<TAlgorithm, TOwner, TValue>(IParameter<TOwner, TValue> Parameter) : TuningSetter<TAlgorithm>
    where TAlgorithm : class, TOwner
    where TOwner : class, IConfigurationNode
{
    internal override TAlgorithm Apply(TAlgorithm algorithm, object? value) => (TAlgorithm)Parameter.With(algorithm, (TValue)value!);
}

internal sealed record PathSetter<TAlgorithm, TOwner, TValue>(ParameterPath<TOwner, TValue> Path) : TuningSetter<TAlgorithm>
    where TAlgorithm : class, TOwner
    where TOwner : class, IConfigurationNode
{
    internal override TAlgorithm Apply(TAlgorithm algorithm, object? value) => algorithm.WithParameterValue(Path, (TValue)value!);
}
