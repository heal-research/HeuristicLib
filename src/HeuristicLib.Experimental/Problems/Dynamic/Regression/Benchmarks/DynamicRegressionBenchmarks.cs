using System.Globalization;
using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Problems.Dynamic.Regression;

/// <summary>
/// Generates materialized instances for stationary controls and custom epoch-based concept changes.
/// The drift families are adaptations, not reproductions of the published FriedmanDrift schedules.
/// </summary>
public static class DynamicRegressionBenchmarks
{
    public static DynamicRegressionInstance CreateFriedmanStationary(
        string id, int seed, int sampleCount = 256, double noiseStandardDeviation = 1, int irrelevantFeatureCount = 5) =>
        Create(id, seed, sampleCount, noiseStandardDeviation, FeatureCount(5, irrelevantFeatureCount), [Friedman(false).Build()], [0],
            "friedman-stationary", [new("irrelevantFeatureCount", irrelevantFeatureCount.ToString(CultureInfo.InvariantCulture))],
            "https://doi.org/10.1214/aos/1176347963");

    /// <remarks>
    /// Alternates the Friedman target with a variable-permuted target, holding each for the supplied number of epochs.
    /// Strength interpolates the original and permuted functions: zero is stationary, one is a complete substitution.
    /// Additional input columns remain irrelevant. This family changes interactions without changing P(X).
    /// Transition epochs interpolate the target function deterministically, rather than mixing rows from two concepts.
    /// </remarks>
    public static DynamicRegressionInstance CreateFriedmanVariableDrift(
        string id, int seed, int sampleCount = 256, double noiseStandardDeviation = 1,
        double changeStrength = 1, int epochsPerConcept = 1, int irrelevantFeatureCount = 5, int transitionEpochs = 0) =>
        CreateDrift(id, seed, sampleCount, noiseStandardDeviation, 5, irrelevantFeatureCount,
            Friedman(false), Friedman(true), changeStrength, epochsPerConcept, transitionEpochs, "friedman-variable-drift",
            "https://doi.org/10.1007/s10618-010-0201-y");

    /// <remarks>
    /// A custom target 5*sin(2*pi*x1)*sin(2*pi*x2) + 2*x3, changing to
    /// 5*sin(2*pi*x2)*sin(2*pi*x3) + 2*x1. Products of oscillations require a different structure from Friedman's
    /// sine of an input product. Other columns are independent distractors. No published-generator equivalence is claimed.
    /// </remarks>
    public static DynamicRegressionInstance CreateOscillatoryProductDrift(
        string id, int seed, int sampleCount = 256, double noiseStandardDeviation = 1,
        double changeStrength = 1, int epochsPerConcept = 1, int irrelevantFeatureCount = 5, int transitionEpochs = 0)
    {
        var x1 = Variable("x1");
        var x2 = Variable("x2");
        var x3 = Variable("x3");
        var frequency = Constant(2 * Math.PI);
        var original = Constant(5) * Sin(frequency * x1) * Sin(frequency * x2) + Constant(2) * x3;
        var changed = Constant(5) * Sin(frequency * x2) * Sin(frequency * x3) + Constant(2) * x1;
        return CreateDrift(id, seed, sampleCount, noiseStandardDeviation, 3, irrelevantFeatureCount,
            original, changed, changeStrength, epochsPerConcept, transitionEpochs, "oscillatory-product-drift", null);
    }

    /// <remarks>
    /// A custom target 10*aq(x1*x2, 3*x3) + 5*x4, changing to 10*aq(x3*x4, 3*x1) + 5*x2,
    /// where aq(a,b) = a/sqrt(1+b*b). Input-dependent attenuation adds a structure without division poles.
    /// The candidate grammar needs analytic quotient (or an equivalent expression). No published-generator equivalence is claimed.
    /// </remarks>
    public static DynamicRegressionInstance CreateSaturatingInteractionDrift(
        string id, int seed, int sampleCount = 256, double noiseStandardDeviation = 1,
        double changeStrength = 1, int epochsPerConcept = 1, int irrelevantFeatureCount = 5, int transitionEpochs = 0)
    {
        var x1 = Variable("x1");
        var x2 = Variable("x2");
        var x3 = Variable("x3");
        var x4 = Variable("x4");
        var original = Constant(10) * AnalyticQuotient(x1 * x2, Constant(3) * x3) + Constant(5) * x4;
        var changed = Constant(10) * AnalyticQuotient(x3 * x4, Constant(3) * x1) + Constant(5) * x2;
        return CreateDrift(id, seed, sampleCount, noiseStandardDeviation, 4, irrelevantFeatureCount,
            original, changed, changeStrength, epochsPerConcept, transitionEpochs, "saturating-interaction-drift", null);
    }

    /// <remarks>
    /// A custom two-variable family alternating x1² + x2 and an interpolation toward x1*x2 + x1 + x2.
    /// No published benchmark equivalence is claimed.
    /// </remarks>
    public static DynamicRegressionInstance CreatePolynomialStructuralDrift(
        string id, int seed, int sampleCount = 256, double noiseStandardDeviation = 0.1,
        double changeStrength = 1, int epochsPerConcept = 1)
    {
        ValidateDrift(changeStrength, epochsPerConcept);
        var x1 = Variable("x1");
        var x2 = Variable("x2");
        var original = x1 * x1 + x2;
        var changed = Constant(1 - changeStrength) * original + Constant(changeStrength) * (x1 * x2 + x1 + x2);
        return Create(id, seed, sampleCount, noiseStandardDeviation, 2, [original.Build(), changed.Build()],
            Sequence(epochsPerConcept), "polynomial-structural-drift", DriftParameters(changeStrength, epochsPerConcept), null);
    }

    private static ExpressionDraft Friedman(bool permuted)
    {
        var x1 = Variable(permuted ? "x4" : "x1");
        var x2 = Variable(permuted ? "x5" : "x2");
        var x3 = Variable(permuted ? "x2" : "x3");
        var x4 = Variable(permuted ? "x1" : "x4");
        var x5 = Variable(permuted ? "x3" : "x5");
        return Constant(10) * Sin(Constant(Math.PI) * x1 * x2)
            + Constant(20) * Square(x3 - Constant(0.5)) + Constant(10) * x4 + Constant(5) * x5;
    }

    private static DynamicRegressionInstance CreateDrift(
        string id, int seed, int sampleCount, double noiseStandardDeviation, int relevantFeatureCount, int irrelevantFeatureCount,
        ExpressionDraft original, ExpressionDraft alternate, double changeStrength, int epochsPerConcept, int transitionEpochs,
        string generator, string? source)
    {
        ValidateDrift(changeStrength, epochsPerConcept);
        ArgumentOutOfRangeException.ThrowIfNegative(transitionEpochs);
        if ((long)epochsPerConcept + transitionEpochs > int.MaxValue / 2)
            throw new ArgumentOutOfRangeException(nameof(transitionEpochs));
        var featureCount = FeatureCount(relevantFeatureCount, irrelevantFeatureCount);
        var changed = Interpolate(original, alternate, changeStrength);
        var targets = new List<ExpressionTree> { original.Build(), changed.Build() };
        for (var step = 1; step <= transitionEpochs; step++)
            targets.Add(Interpolate(original, alternate, changeStrength * step / (transitionEpochs + 1)).Build());
        int[] sequence = [.. Enumerable.Repeat(0, epochsPerConcept), .. Enumerable.Range(2, transitionEpochs),
            .. Enumerable.Repeat(1, epochsPerConcept), .. Enumerable.Range(2, transitionEpochs).Reverse()];
        RegressionGenerationParameter[] parameters = [.. DriftParameters(changeStrength, epochsPerConcept),
            new("irrelevantFeatureCount", irrelevantFeatureCount.ToString(CultureInfo.InvariantCulture)),
            new("transitionEpochs", transitionEpochs.ToString(CultureInfo.InvariantCulture)),
            new("transitionKind", "deterministic-function-interpolation"),
            new("recurrence", "cyclic-original-alternate-original")];
        return Create(id, seed, sampleCount, noiseStandardDeviation, featureCount, targets, sequence, generator, parameters, source);
    }

    private static ExpressionDraft Interpolate(ExpressionDraft original, ExpressionDraft alternate, double strength) =>
        strength switch
        {
            0 => original,
            1 => alternate,
            _ when original == alternate => original,
            _ => Constant(1 - strength) * original + Constant(strength) * alternate
        };

    private static int FeatureCount(int relevantFeatureCount, int irrelevantFeatureCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(irrelevantFeatureCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(irrelevantFeatureCount, int.MaxValue - relevantFeatureCount);
        return relevantFeatureCount + irrelevantFeatureCount;
    }

    private static DynamicRegressionInstance Create(
        string id, int seed, int sampleCount, double noiseStandardDeviation, int featureCount,
        IReadOnlyList<ExpressionTree> targets, IReadOnlyList<int> sequence, string generator,
        IReadOnlyList<RegressionGenerationParameter> driftParameters, string? source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleCount);
        if (!double.IsFinite(noiseStandardDeviation) || noiseStandardDeviation < 0)
            throw new ArgumentOutOfRangeException(nameof(noiseStandardDeviation));
        var random = RandomNumberGenerator.Create(seed);
        var inputRandom = random.Fork(0);
        var inputs = new DataFrame(Enumerable.Range(1, featureCount)
            .Select(index => new Series<double>($"x{index}", inputRandom.NextDoubles(sampleCount))));
        var noise = noiseStandardDeviation == 0 ? new double[sampleCount]
            : random.Fork(1).NextNormals(sampleCount, sigma: noiseStandardDeviation);
        RegressionGenerationParameter[] parameters = [
            new("sampleCount", sampleCount.ToString(CultureInfo.InvariantCulture)),
            new("noiseStandardDeviation", noiseStandardDeviation.ToString("R", CultureInfo.InvariantCulture)),
            new("inputDistribution", "independent-uniform-[0,1)"),
            .. driftParameters
        ];
        return new DynamicRegressionInstance(id, inputs, targets, sequence, noise,
            new RegressionInstanceProvenance(generator, "1", seed, parameters, source));
    }

    private static int[] Sequence(int epochsPerConcept) =>
        [.. Enumerable.Repeat(0, epochsPerConcept), .. Enumerable.Repeat(1, epochsPerConcept)];

    private static RegressionGenerationParameter[] DriftParameters(double strength, int epochsPerConcept) =>
        [new("changeStrength", strength.ToString("R", CultureInfo.InvariantCulture)),
            new("epochsPerConcept", epochsPerConcept.ToString(CultureInfo.InvariantCulture))];

    private static void ValidateDrift(double strength, int epochsPerConcept)
    {
        if (!double.IsFinite(strength) || strength < 0 || strength > 1)
            throw new ArgumentOutOfRangeException(nameof(strength));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(epochsPerConcept);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(epochsPerConcept, int.MaxValue / 2);
    }
}
