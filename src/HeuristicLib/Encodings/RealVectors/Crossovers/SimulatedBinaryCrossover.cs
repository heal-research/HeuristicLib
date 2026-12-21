using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <remarks>
/// Described as simulated binary crossover (SBX) by Deb and Agrawal (1995), Simulated Binary Crossover for Continuous
/// Search Space, Complex Systems 9(2).
/// </remarks>
public record SimulatedBinaryCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>
{
    /// <summary>
    /// Controls how close the offspring stays to its parents. Larger values concentrate offspring near the parents;
    /// typical values are in the range <c>[2;5]</c>.
    /// </summary>
    /// <remarks>
    /// A value below zero spreads offspring further apart than their parents. At <c>-1</c> the spread factor is zero or
    /// infinite depending on the draw, and below <c>-1</c> contraction and expansion swap. Positive infinity and
    /// <c>NaN</c> mean no spread: each crossed position takes a parent value. The result is not restricted to the
    /// search space bounds.
    /// </remarks>
    public double Contiguity { get; init; } = 2;

    public static Parameter<SimulatedBinaryCrossover, double> ContiguityParameter { get; } =
        new(nameof(Contiguity), static crossover => crossover.Contiguity, static (crossover, value) => crossover with { Contiguity = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [ContiguityParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) => Cross(random, parents.Parent1, parents.Parent2, Contiguity);

    /// <summary>
    ///   Performs the simulated binary crossover on a real vector. Each position is crossed with a probability of 50% and if
    ///   crossed either a contracting crossover or an expanding crossover is performed, again with equal probability. A
    ///   vector with a single position is always crossed, without drawing for the decision.
    ///   For more details refer to the paper by Deb and Agrawal.
    /// </summary>
    /// <remarks>
    ///   The result is not restricted by the search space bounds. Clamp it afterwards where the bounds must hold.
    /// </remarks>
    /// <param name="random">The random number generator to use.</param>
    /// <param name="parent1">The first parent.</param>
    /// <param name="parent2">The second parent.</param>
    /// <param name="contiguity">
    ///   Specifies how close a child should be to its parents; larger values mean closer. Typical values are in the
    ///   range [2;5]. See <see cref="Contiguity"/> for the behavior outside that range.
    /// </param>
    public static RealVector Cross(IRandomNumberGenerator random, RealVector parent1, RealVector parent2, double contiguity)
    {
        var length = parent1.Count;
        var result = new double[length];
        for (var i = 0; i < length; i++)
        {
            if (length == 1 || random.NextDouble() < 0.5)
            {
                // cross this variable
                var u = random.NextDouble();
                var beta = u switch
                {
                    < 0.5 => Math.Pow(2 * u, 1.0 / (contiguity + 1)),
                    > 0.5 => Math.Pow(0.5 / (1.0 - u), 1.0 / (contiguity + 1)),
                    0.5 => 1,
                    _ => 0
                };
                if (double.IsNaN(beta))
                    beta = 1;

                result[i] = Offspring(parent1[i], parent2[i], beta, lower: random.NextDouble() < 0.5);
            }
            else
            {
                result[i] = parent1[i];
            }
        }

        return RealVector.FromOwnedArray(result);
    }

    // A spread factor of one reproduces a parent exactly. Otherwise the offspring ((a + b) + signedBeta * |a - b|) / 2
    // is halved last, in a single rounding, so subnormal parents are not halved first. Only when a term overflows is it
    // computed in half units, and when the spread alone overflows, combining it with the midpoint in one rounding still
    // yields a finite offspring.
    private static double Offspring(double a, double b, double beta, bool lower)
    {
        // Equal parents never spread, so an infinite factor times their zero distance does not yield NaN.
#pragma warning disable S1244 // exact comparison is the intended semantics here
        if (beta == 1 || a == b)
            return lower ? Math.Min(a, b) : Math.Max(a, b);
#pragma warning restore S1244

        var signedBeta = lower ? -beta : beta;
        var direct = 0.5 * ((a + b) + (signedBeta * Math.Abs(a - b)));
        if (double.IsFinite(direct))
            return direct;

        var midpoint = Midpoint(a, b);
        var halfDistance = HalfDistance(a, b);
        // Distinct subnormal parents can halve their distance to zero, so an infinite factor spreads the unhalved distance.
        if (halfDistance == 0)
            return midpoint + (signedBeta * Math.Abs(a - b) / 2.0);

        var spread = signedBeta * halfDistance;
        return double.IsFinite(spread) ? midpoint + spread : Math.FusedMultiplyAdd(signedBeta, halfDistance, midpoint);
    }

    // Halve before combining only when the direct sum or difference overflows, so tiny values do not underflow.
    private static double Midpoint(double a, double b)
    {
        var sum = a + b;
        return double.IsFinite(sum) ? sum / 2.0 : (a * 0.5) + (b * 0.5);
    }

    private static double HalfDistance(double a, double b)
    {
        var difference = a - b;
        return double.IsFinite(difference) ? Math.Abs(difference) / 2.0 : Math.Abs((a * 0.5) - (b * 0.5));
    }

    protected RealVector Cross(IRandomNumberGenerator random, RealVector[] parents)
    {
        return Cross(random, parents[0], parents[1], Contiguity);
    }
}

public static class Sbx
{
    /// <summary>
    ///   Simulated Binary Crossover (SBX) for two parents p1, p2.
    ///   - RealVector length is nVar and must match encoding.Minimum/Maximum length.
    ///   - Scalar eta, probVar, probBin to mirror the Python source.
    ///   Returns (child1, child2).
    /// </summary>
    public static (RealVector child1, RealVector child2) CrossSbx(RealVector p1, RealVector p2, BoundedRealVectorSearchSpace searchSpace, double eta, double probVar, double probBin, IRandomNumberGenerator rng, double eps = 1.0e-14)
    {
        var nVar = p1.Count;
        var xl = searchSpace.Minimum; // IReadOnlyList<double>
        var xu = searchSpace.Maximum;

        // Children start as copies (preserve parents where crossover does not apply)
        double[] c1 = [.. p1];
        double[] c2 = [.. p2];

        for (var v = 0; v < nVar; v++)
        {
            var x1 = p1[v];
            var x2 = p2[v];

            // skip fixed variables (equal bounds)
#pragma warning disable S1244
            if (xl[v % xl.Count] == xu[v % xu.Count])
            {
#pragma warning restore S1244
                continue;
            }

            // per-variable crossover decision (scalar probVar)
            var doCross = rng.NextDouble() < probVar;

            // disable if too close
            if (Math.Abs(x1 - x2) <= eps)
            {
                doCross = false;
            }

            if (!doCross)
            {
                continue;
            }

            // SBX core
            var y1 = Math.Min(x1, x2);
            var y2 = Math.Max(x1, x2);
            var delta = y2 - y1;

            if (delta <= eps)
            {
                continue;
            }

            var rv = rng.NextDouble(); // one random per locus (as in Python)

            // lower side
            var beta = 1.0 + (2.0 * RatioToDistance(y1, xl[v % xl.Count], y1, y2));
            var betaq = SpreadOrNone(CalcBetaQ(beta, eta, rv));
            var cc1 = SpreadFromMidpoint(y1, y2, -betaq, delta);

            // upper side
            beta = 1.0 + (2.0 * RatioToDistance(xu[v % xu.Count], y2, y1, y2));
            betaq = SpreadOrNone(CalcBetaQ(beta, eta, rv));
            var cc2 = SpreadFromMidpoint(y1, y2, betaq, delta);

            // map back to each parent�s side
            var ch1 = x1 < x2 ? cc1 : cc2; // child for parent 1
            var ch2 = x1 < x2 ? cc2 : cc1; // child for parent 2

            // exchange with XOR: (rng < probBin) XOR (x1 > x2)
            if ((rng.NextDouble() < probBin) ^ (x1 > x2))
            {
                (ch1, ch2) = (ch2, ch1);
            }

            c1[v] = ch1;
            c2[v] = ch2;
        }

        return (RealVector.Clamp(RealVector.FromOwnedArray(c1), searchSpace.Minimum, searchSpace.Maximum),
            RealVector.Clamp(RealVector.FromOwnedArray(c2), searchSpace.Minimum, searchSpace.Maximum));
    }

    // An undefined spread factor, as from a NaN distribution index, keeps the parent values.
    private static double SpreadOrNone(double betaq) => double.IsNaN(betaq) ? 1.0 : betaq;

    // 0.5 * (y1 + y2 + signedBetaq * delta). A finite result means no term overflowed; otherwise it is computed in half
    // units, so huge parents or an infinite spread never meet opposite infinities. The clamp afterwards cuts an infinite
    // child.
    private static double SpreadFromMidpoint(double y1, double y2, double signedBetaq, double delta)
    {
        // A spread of one reproduces the parent on that side, which rounding the sum of distant parents can miss.
#pragma warning disable S1244 // exact comparison is the intended semantics here
        if (signedBetaq == -1)
            return y1;
        if (signedBetaq == 1)
            return y2;
#pragma warning restore S1244

        var value = 0.5 * (y1 + y2 + (signedBetaq * delta));
        if (double.IsFinite(value))
            return value;

        return (y1 * 0.5) + (y2 * 0.5) + (signedBetaq * ((y2 * 0.5) - (y1 * 0.5)));
    }

    // (a - b) / (y2 - y1), in half units when the parent distance or the distance to the bound overflows, so the ratio
    // keeps its value.
    private static double RatioToDistance(double a, double b, double y1, double y2)
    {
        var numerator = a - b;
        var distance = y2 - y1;
        if (double.IsFinite(numerator) && double.IsFinite(distance))
            return numerator / distance;

        return ((a * 0.5) - (b * 0.5)) / ((y2 * 0.5) - (y1 * 0.5));
    }

    public static double CalcBetaQ(double beta, double d, double rv)
    {
        var alpha = 2.0 - Math.Pow(beta, -(d + 1.0));
        return rv <= 1.0 / alpha
            ? Math.Pow(rv * alpha, 1.0 / (d + 1.0))
            : Math.Pow(1.0 / (2.0 - (rv * alpha)), 1.0 / (d + 1.0));
    }
}

/// <summary>
/// Simulated binary crossover whose spread at each variable shrinks with the distance of the parents to the search space
/// bounds. The result is clamped to the bounds.
/// </summary>
/// <remarks>
/// Described as simulated binary crossover (SBX) by Deb and Agrawal (1995), Simulated Binary Crossover for Continuous
/// Search Space, Complex Systems 9(2). The bounded spread and the per-variable, exchange and swap probabilities follow
/// the SBX implementation of pymoo.
/// </remarks>
public record BoundedSimulatedBinaryCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>
{
    /// <summary>
    /// Probability of crossing an individual variable, normally in <c>[0,1]</c>.
    /// </summary>
    /// <remarks>
    /// Used as a threshold: at most zero, and <c>NaN</c>, never crosses a variable, while at least one always does.
    /// </remarks>
    public double ProbVar { get; init; } = 0.5;

    /// <summary>
    /// Distribution index controlling how close the offspring stays to its parents. Larger values concentrate
    /// offspring near the parents; typical values are in the range <c>[5;30]</c>.
    /// </summary>
    /// <remarks>
    /// A value below zero spreads offspring further apart than their parents, and at or below <c>-1</c> the spread
    /// follows the same arithmetic. Positive infinity and <c>NaN</c> mean no spread. The result is clamped to the
    /// search space bounds.
    /// </remarks>
    public double Eta { get; init; } = 15.0;

    /// <summary>
    /// Probability that the whole call performs the offspring exchange at all, drawn once per call rather than per
    /// variable. Normally in <c>[0,1]</c>; the default of <c>1</c> always exchanges.
    /// </summary>
    /// <remarks>
    /// Used as a threshold: at most zero, and <c>NaN</c>, always skips the exchange, while at least one always
    /// performs it. Without the exchange, the first child of every crossed variable is the one on the lower side,
    /// whatever the order of the parents.
    /// </remarks>
    public double ProbExch { get; init; } = 1.0;

    /// <summary>
    /// Probability of swapping the two offspring at a crossed variable, normally in <c>[0,1]</c>. Unswapped, the first
    /// child takes the lower side, as in the pymoo source; a swap gives it the upper side.
    /// </summary>
    /// <remarks>
    /// Used as a threshold: at most zero, and <c>NaN</c>, never swaps, while at least one always swaps.
    /// </remarks>
    public double ProbBin { get; init; } = 0.5;

    public static Parameter<BoundedSimulatedBinaryCrossover, double> ProbVarParameter { get; } =
        new(nameof(ProbVar), static crossover => crossover.ProbVar, static (crossover, value) => crossover with { ProbVar = value });

    public static Parameter<BoundedSimulatedBinaryCrossover, double> EtaParameter { get; } =
        new(nameof(Eta), static crossover => crossover.Eta, static (crossover, value) => crossover with { Eta = value });

    public static Parameter<BoundedSimulatedBinaryCrossover, double> ProbExchParameter { get; } =
        new(nameof(ProbExch), static crossover => crossover.ProbExch, static (crossover, value) => crossover with { ProbExch = value });

    public static Parameter<BoundedSimulatedBinaryCrossover, double> ProbBinParameter { get; } =
        new(nameof(ProbBin), static crossover => crossover.ProbBin, static (crossover, value) => crossover with { ProbBin = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [ProbVarParameter, EtaParameter, ProbExchParameter, ProbBinParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public (RealVector child1, RealVector child2) Do(RealVector p1, RealVector p2, BoundedRealVectorSearchSpace searchSpace, IRandomNumberGenerator rng, double? eta = null, double? probVar = null, double? probBin = null)
    {
        var e = eta ?? Eta;
        var pv = probVar ?? ProbVar;
        var pb = probBin ?? ProbBin;

        // One strict threshold draw gates the exchange for the whole call.
        if (!rng.NextBool(ProbExch))
        {
            pb = 0.0;
        }

        var (c1, c2) = Sbx.CrossSbx(p1, p2, searchSpace, e, pv, pb, rng);
        return (c1, c2);
    }

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) => Do(parents.Parent1, parents.Parent2, searchSpace, random).child1;
}
