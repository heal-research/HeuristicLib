using System.Diagnostics;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

/// <summary>An algorithm prototype and the parameters a meta-optimization varies on it, each named by its path, with the values it may take.</summary>
/// <remarks>
/// <para>
/// Each varied parameter occupies one position of the genotype. Real intervals and logarithmic scales use its real part;
/// integer intervals and listed values use its integer part.
/// </para>
/// <para>
/// Each path must name a parameter of the prototype when it is added. Decoding sets the parameters on the prototype in the
/// order they were added, so a later path sets the parameter on the configuration an earlier choice placed. Add the
/// choice of a configuration before the parameters inside it, because a later choice discards what was set there. To vary
/// a parameter of the chosen configurations, let the prototype hold one of them, let every choice declare the parameter and
/// end the path in its name, as in <c>"Mutator.Positions"</c> or <c>MutatorParameter.Then("Positions")</c>. A descriptor
/// requires a configuration that declares it.
/// </para>
/// </remarks>
public sealed record ParameterSpace<TAlgorithm>
    where TAlgorithm : class, IConfigurationNode
{
    private readonly ValueArray<Dimension> dimensions;

    // Each varied parameter is added once, so the search space is built when the list changes rather than on every read.
    private ValueArray<Dimension> Dimensions
    {
        get => dimensions;
        init
        {
            dimensions = value;
            SearchSpace = CreateSearchSpace(value);
        }
    }

    internal ParameterSpace(TAlgorithm prototype)
    {
        Prototype = prototype;
        dimensions = [];
        SearchSpace = CreateSearchSpace(dimensions);
    }

    /// <summary>The configuration on which decoding sets the varied parameters.</summary>
    public TAlgorithm Prototype { get; }

    /// <summary>The varied paths in the order decoding sets them.</summary>
    public ValueArray<string> Paths => Dimensions.Select(dimension => dimension.Path.Text).ToValueArray();

    /// <summary>Varies the parameter the path names over the domain.</summary>
    /// <remarks>
    /// Bounds must be of the declared type, or of its underlying type for a nullable parameter. A <see cref="CountOrFraction"/>
    /// parameter takes integer bounds as counts and real bounds as fractions. Listed values may be any that
    /// <c>WithParameterValue</c> accepts for the path, such as integers for a real parameter.
    /// </remarks>
    /// <exception cref="ArgumentException">The path names no parameter of the prototype, or the domain does not fit it.</exception>
    public ParameterSpace<TAlgorithm> VaryBy<TValue>(ParameterPath path, ParameterDomain<TValue> domain)
    {
        var parameter = path.GetParameter(Prototype);
        if (domain.Choices.Count == 0)
            CheckType(path, parameter, typeof(TValue));
        foreach (var choice in domain.Choices)
            path.WithValue(Prototype, choice);
        return this with { Dimensions = [.. Dimensions, new Dimension(path, domain)] };
    }

    /// <summary>Varies the parameter a string path names, such as <c>Mutator.Positions</c>, over the domain.</summary>
    /// <remarks>This varies the path <see cref="ParameterPath.Parse"/> reads from the string.</remarks>
    /// <exception cref="ArgumentException">The path names no parameter of the prototype, or the domain does not fit it.</exception>
    public ParameterSpace<TAlgorithm> VaryBy<TValue>(string path, ParameterDomain<TValue> domain)
    {
        return VaryBy(ParameterPath.Parse(path), domain);
    }

    /// <summary>The meta-optimization search space, with one position per varied parameter in its real or integer part.</summary>
    public CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> SearchSpace { get; private init; }

    /// <summary>Returns the prototype with each varied parameter set to the value the genotype encodes.</summary>
    /// <exception cref="ArgumentException">A path does not resolve after an earlier choice replaced a configuration on it.</exception>
    public TAlgorithm Decode(CompositeGenotype<RealVector, IntegerVector> genotype)
    {
        var algorithm = Prototype;
        var real = 0;
        var integer = 0;
        foreach (var dimension in Dimensions)
        {
            var value = dimension.Domain.Position switch
            {
                RealPosition position => position.Decode(genotype.Part1[real++]),
                IntegerPosition position => position.Decode(genotype.Part2[integer++]),
                _ => throw new UnreachableException(),
            };
            algorithm = dimension.Path.WithValue(algorithm, value);
        }
        return algorithm;
    }

    private static CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> CreateSearchSpace(ValueArray<Dimension> dimensions)
    {
        var positions = dimensions.Select(dimension => dimension.Domain.Position).ToArray();
        var reals = positions.OfType<RealPosition>().ToArray();
        var integers = positions.OfType<IntegerPosition>().ToArray();
        var real = new BoundedRealVectorSearchSpace(reals.Length,
            new RealVector(reals.Select(position => position.Minimum)), new RealVector(reals.Select(position => position.Maximum)));
        var integer = new IntegerVectorSearchSpace(integers.Length,
            new IntegerVector(integers.Select(position => position.Minimum)), new IntegerVector(integers.Select(position => position.Maximum)));
        return real.CombinedWith<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>(integer);
    }

    private static void CheckType(ParameterPath path, IParameter parameter, Type numeric)
    {
        var declared = parameter.ValueType;
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (type == numeric || type == typeof(CountOrFraction))
            return;
        throw new ArgumentException(type == typeof(int) || type == typeof(double)
            ? $"'{path.Text}' is declared as {type.Name}; state bounds of that type to vary it."
            : $"'{path.Text}' is declared as neither an integer nor a real number; list its values with ParameterDomain.OneOf to vary it.", nameof(path));
    }

    private sealed record Dimension(ParameterPath Path, IParameterDomain Domain);
}

/// <summary>Starts parameter spaces and varies parameters by descriptor.</summary>
public static class ParameterSpaceExtensions
{
    extension<TAlgorithm>(TAlgorithm prototype) where TAlgorithm : class, IConfigurationNode
    {
        /// <summary>Starts a parameter space with this configuration as its prototype, which varies nothing yet.</summary>
        public ParameterSpace<TAlgorithm> AsParameterSpace() => new(prototype);
    }

    extension<TAlgorithm, TOwner, TValue>(ParameterSpace<TAlgorithm> space)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
    {
        /// <summary>Varies the parameter over the domain. The descriptor may be declared on an ancestor type of the prototype.</summary>
        /// <exception cref="ArgumentException">The prototype does not declare the descriptor.</exception>
        public ParameterSpace<TAlgorithm> VaryBy(IParameter<TOwner, TValue> parameter, ParameterDomain<TValue> domain)
        {
            return space.VaryBy(new ParameterPath<TOwner, TValue>(parameter), domain);
        }
    }

    extension<TAlgorithm, TOwner, TValue>(ParameterSpace<TAlgorithm> space)
        where TAlgorithm : class, TOwner
        where TOwner : class, IConfigurationNode
        where TValue : struct
    {
        /// <inheritdoc cref="VaryBy{TAlgorithm, TOwner, TValue}(ParameterSpace{TAlgorithm}, IParameter{TOwner, TValue}, ParameterDomain{TValue})"/>
        public ParameterSpace<TAlgorithm> VaryBy(IParameter<TOwner, TValue?> parameter, ParameterDomain<TValue> domain)
        {
            return space.VaryBy(new ParameterPath<TOwner, TValue?>(parameter), domain);
        }
    }
}
