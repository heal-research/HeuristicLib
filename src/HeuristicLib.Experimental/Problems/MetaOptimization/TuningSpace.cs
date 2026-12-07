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
/// a parameter of the chosen configurations, let the prototype hold one of them, let every choice declare the parameter and
/// name it by a string path, which is matched by name on each decoded configuration. A descriptor or composed path
/// requires the configurations that declare its descriptors.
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
    public ValueArray<string> Paths => Tuned.Select(parameter => parameter.Path.Text).ToValueArray();

    /// <summary>Tunes the parameter the path names over the values.</summary>
    /// <remarks>
    /// Bounds must be of the declared type, or of its underlying type for a nullable parameter. A <see cref="CountOrFraction"/>
    /// parameter takes integer bounds as counts and real bounds as fractions. Listed values may be any that
    /// <c>WithParameterValue</c> accepts for the path, such as integers for a real parameter.
    /// </remarks>
    /// <exception cref="ArgumentException">The path names no parameter of the prototype, or the values do not fit it.</exception>
    public TuningSpace<TAlgorithm> Tune<TValue>(string path, TuningValues<TValue> values)
    {
        var parameterPath = Prototype.GetParameterPath(path);
        if (values.Choices.Count == 0)
            CheckType(parameterPath, typeof(TValue));
        foreach (var choice in values.Choices)
            parameterPath.WithValue(Prototype, choice);
        return Add(parameterPath, byName: true, values);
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
        foreach (var parameter in Tuned)
        {
            var value = parameter.Values.Position switch
            {
                RealPosition position => position.Decode(genotype.Part1[real++]),
                IntegerPosition position => position.Decode(genotype.Part2[integer++]),
                _ => throw new UnreachableException(),
            };
            var path = parameter.ByName ? algorithm.GetParameterPath(parameter.Path.Text) : parameter.Path;
            algorithm = path.WithValue(algorithm, value);
        }
        return algorithm;
    }

    // A string path is matched by name again on each decoded configuration; a descriptor path applies its descriptors.
    internal TuningSpace<TAlgorithm> Add(ParameterPath path, bool byName, ITuningValues values)
    {
        // Reading the path reports a configuration on it that does not declare the next descriptor.
        path.GetValue(Prototype);
        return this with { Tuned = [.. Tuned, new TunedParameter(path, byName, values)] };
    }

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

    private static void CheckType(ParameterPath path, Type numeric)
    {
        var declared = path.Parameter.ValueType;
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (type == numeric || type == typeof(CountOrFraction))
            return;
        throw new ArgumentException(type == typeof(int) || type == typeof(double)
            ? $"'{path.Text}' is declared as {type.Name}; state bounds of that type to tune it."
            : $"'{path.Text}' is declared as neither an integer nor a real number; list its values with TuningValues.OneOf to tune it.", nameof(path));
    }

    private sealed record TunedParameter(ParameterPath Path, bool ByName, ITuningValues Values);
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
        where TOwner : class, IConfigurationNode =>
        space.Tune(new ParameterPath<TOwner, TValue>(parameter), values);

    /// <inheritdoc cref="Tune{TAlgorithm, TOwner, TValue}(TuningSpace{TAlgorithm}, IParameter{TOwner, TValue}, TuningValues{TValue})"/>
    public static TuningSpace<TAlgorithm> Tune<TAlgorithm, TOwner, TValue>(
        this TuningSpace<TAlgorithm> space, IParameter<TOwner, TValue?> parameter, TuningValues<TValue> values)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
        where TValue : struct =>
        space.Tune(new ParameterPath<TOwner, TValue?>(parameter), values);

    /// <summary>Tunes the parameter a composed path names over the values, such as a setting of a child configuration.</summary>
    /// <exception cref="ArgumentException">The path does not resolve against the prototype.</exception>
    public static TuningSpace<TAlgorithm> Tune<TAlgorithm, TOwner, TValue>(
        this TuningSpace<TAlgorithm> space, ParameterPath<TOwner, TValue> path, TuningValues<TValue> values)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode =>
        space.Add(path, byName: false, values);

    /// <inheritdoc cref="Tune{TAlgorithm, TOwner, TValue}(TuningSpace{TAlgorithm}, ParameterPath{TOwner, TValue}, TuningValues{TValue})"/>
    public static TuningSpace<TAlgorithm> Tune<TAlgorithm, TOwner, TValue>(
        this TuningSpace<TAlgorithm> space, ParameterPath<TOwner, TValue?> path, TuningValues<TValue> values)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
        where TValue : struct =>
        space.Add(path, byName: false, values);
}
