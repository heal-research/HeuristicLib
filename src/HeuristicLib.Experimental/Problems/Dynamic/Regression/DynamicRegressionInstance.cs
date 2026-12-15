using HEAL.HeuristicLib.Collections;
using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;

namespace HEAL.HeuristicLib.Problems.Dynamic.Regression;

/// <summary>
/// An immutable input design, target catalog, repeating concept sequence and realized additive noise.
/// Creating runs from this instance consumes no environment randomness.
/// </summary>
public sealed class DynamicRegressionInstance
{
    public DynamicRegressionInstance(
        string id, DataFrame inputs, IReadOnlyList<ExpressionTree> targets,
        IReadOnlyList<int> conceptSequence, IReadOnlyList<double> noise,
        RegressionInstanceProvenance provenance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputs.RowCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targets.Count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(conceptSequence.Count);
        if (noise.Count != inputs.RowCount || noise.Any(value => !double.IsFinite(value)))
            throw new ArgumentException("Noise must contain one finite value per input row.", nameof(noise));
        if (conceptSequence.Any(index => index < 0 || index >= targets.Count))
            throw new ArgumentException("Every concept index must refer to a target.", nameof(conceptSequence));
        if (inputs.Columns.Any(column => column is not Series<double> values || values.Values.ToArray().Any(value => !double.IsFinite(value))))
            throw new ArgumentException("Inputs must contain only finite double series.", nameof(inputs));

        Id = id;
        Inputs = inputs;
        Targets = targets.ToValueArray();
        ConceptSequence = conceptSequence.ToValueArray();
        Noise = noise.ToValueArray();
        Provenance = provenance;

        foreach (var target in Targets)
        {
            var values = new double[inputs.RowCount];
            target.Evaluate(inputs, values);
            for (var i = 0; i < values.Length; i++)
            {
                if (!double.IsFinite(values[i]) || !double.IsFinite(values[i] + Noise[i]))
                    throw new ArgumentException("Targets and noisy labels must be finite on every input row.", nameof(targets));
            }
        }
    }

    public string Id { get; }
    public DataFrame Inputs { get; }
    public ValueArray<ExpressionTree> Targets { get; }
    public ValueArray<int> ConceptSequence { get; }
    public ValueArray<double> Noise { get; }
    public RegressionInstanceProvenance Provenance { get; }
}

public sealed record RegressionGenerationParameter(string Name, string Value);

public sealed record RegressionInstanceProvenance
{
    public RegressionInstanceProvenance(string generator, string version, int? seed,
        IReadOnlyList<RegressionGenerationParameter> parameters, string? source = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(generator);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        Generator = generator;
        Version = version;
        Seed = seed;
        Parameters = parameters.ToValueArray();
        Source = source;
    }

    public string Generator { get; }
    public string Version { get; }
    public int? Seed { get; }
    public ValueArray<RegressionGenerationParameter> Parameters { get; }
    public string? Source { get; }
}
