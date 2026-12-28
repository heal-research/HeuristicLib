using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Crosses each element with a probability of 50%, spreading the offspring around both parents by a random distance
/// that <see cref="Contiguity"/> controls (SBX).
/// </summary>
/// <remarks>
/// Described as simulated binary crossover (SBX) by Deb and Agrawal (1995), Simulated Binary Crossover for Continuous
/// Search Space, Complex Systems 9(2).
/// </remarks>
[Configuration("RealVector.SimulatedBinaryCrossover")]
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

    public override RealVector CrossParents(
        Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, Contiguity);

    /// <summary>
    ///   Performs the simulated binary crossover on a real vector. Each position is crossed with a probability of 50% and if
    ///   crossed either a contracting crossover or an expanding crossover is performed, again with equal probability. A
    ///   vector with a single position is always crossed, without drawing for the decision.
    ///   For more details refer to the paper by Deb and Agrawal.
    /// </summary>
    /// <remarks>
    ///   The result is not restricted by the search space bounds. Clamp it afterwards where the bounds must hold.
    /// </remarks>
    /// <param name="parent1">The first parent.</param>
    /// <param name="parent2">The second parent.</param>
    /// <param name="random">The random number generator to use.</param>
    /// <param name="contiguity">
    ///   Specifies how close a child should be to its parents; larger values mean closer. Typical values are in the
    ///   range [2;5]. See <see cref="Contiguity"/> for the behavior outside that range.
    /// </param>
    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, double contiguity)
    {
        var length = parent1.Count;
        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var result = new double[length];
        var exponent = 1.0 / (contiguity + 1);
        for (var i = 0; i < length; i++)
        {
            if (length == 1 || random.NextDouble() < 0.5)
            {
                // cross this variable
                var u = random.NextDouble();
                var beta = u switch
                {
                    < 0.5 => Math.Pow(2 * u, exponent),
                    > 0.5 => Math.Pow(0.5 / (1.0 - u), exponent),
                    0.5 => 1,
                    _ => 0
                };
                if (double.IsNaN(beta))
                    beta = 1;

                result[i] = Offspring(p1[i], p2[i], beta, lower: random.NextDouble() < 0.5);
            }
            else
            {
                result[i] = p1[i];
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

    protected RealVector Cross(RealVector[] parents, IRandomNumberGenerator random)
    {
        return Cross(parents[0], parents[1], random, Contiguity);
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
[Configuration("RealVector.BoundedSimulatedBinaryCrossover")]
public record BoundedSimulatedBinaryCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>
{
    // Parents at most this far apart count as equal, as in pymoo.
    private const double MinimumParentDistance = 1.0e-14;

    /// <summary>
    /// Probability of crossing an individual variable, normally in <c>[0,1]</c>.
    /// </summary>
    /// <remarks>
    /// Used as a threshold: at most zero, and <c>NaN</c>, never crosses a variable, while at least one always does.
    /// </remarks>
    public double VariableProbability { get; init; } = 0.5;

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
    public double ExchangeProbability { get; init; } = 1.0;

    /// <summary>
    /// Probability of swapping the two offspring at a crossed variable, normally in <c>[0,1]</c>. Unswapped, the first
    /// child takes the lower side, as in the pymoo source; a swap gives it the upper side.
    /// </summary>
    /// <remarks>
    /// Used as a threshold: at most zero, and <c>NaN</c>, never swaps, while at least one always swaps.
    /// </remarks>
    public double SwapProbability { get; init; } = 0.5;

    public static Parameter<BoundedSimulatedBinaryCrossover, double> VariableProbabilityParameter { get; } =
        new(nameof(VariableProbability), static crossover => crossover.VariableProbability, static (crossover, value) => crossover with { VariableProbability = value });

    public static Parameter<BoundedSimulatedBinaryCrossover, double> EtaParameter { get; } =
        new(nameof(Eta), static crossover => crossover.Eta, static (crossover, value) => crossover with { Eta = value });

    public static Parameter<BoundedSimulatedBinaryCrossover, double> ExchangeProbabilityParameter { get; } =
        new(nameof(ExchangeProbability), static crossover => crossover.ExchangeProbability, static (crossover, value) => crossover with { ExchangeProbability = value });

    public static Parameter<BoundedSimulatedBinaryCrossover, double> SwapProbabilityParameter { get; } =
        new(nameof(SwapProbability), static crossover => crossover.SwapProbability, static (crossover, value) => crossover with { SwapProbability = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [VariableProbabilityParameter, EtaParameter, ExchangeProbabilityParameter, SwapProbabilityParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace)
    {
        return CrossFirstChildValidated(
            parents.Parent1, parents.Parent2, random, searchSpace.Minimum, searchSpace.Maximum,
            Eta, VariableProbability, ExchangeProbability, SwapProbability);
    }

    /// <summary>
    /// Crosses two parents of equal length into two children within the bounds of a search space.
    /// </summary>
    public static (RealVector Child1, RealVector Child2) Cross(
        RealVector parent1, RealVector parent2, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace,
        double eta, double variableProbability, double exchangeProbability, double swapProbability)
    {
        if (parent1.Count == searchSpace.Length)
        {
            return CrossValidated(
                parent1, parent2, random, searchSpace.Minimum, searchSpace.Maximum,
                eta, variableProbability, exchangeProbability, swapProbability);
        }

        return Cross(parent1, parent2, random, searchSpace.Minimum, searchSpace.Maximum, eta, variableProbability, exchangeProbability, swapProbability);
    }

    /// <summary>
    /// Crosses two parents of equal length into two children, both clamped to the bounds.
    /// </summary>
    /// <remarks>
    /// The call takes one draw for the exchange. Then each variable takes a draw for the decision to cross it and, when it
    /// is crossed, one for the spread and one for the swap. A variable with equal bounds keeps its parent values without a
    /// draw, and one whose parents are at most 1e-14 apart keeps them after its decision draw.
    /// </remarks>
    /// <param name="parent1">The first parent.</param>
    /// <param name="parent2">The second parent.</param>
    /// <param name="random">The random number generator to use.</param>
    /// <param name="minimum">The lower bounds, which limit the spread. They may be infinite.</param>
    /// <param name="maximum">The upper bounds, which limit the spread. They may be infinite.</param>
    /// <param name="eta">The distribution index. See <see cref="Eta"/>.</param>
    /// <param name="variableProbability">The probability of crossing a variable. See <see cref="VariableProbability"/>.</param>
    /// <param name="exchangeProbability">The probability of the offspring exchange. See <see cref="ExchangeProbability"/>.</param>
    /// <param name="swapProbability">The probability of swapping the offspring of a crossed variable. See <see cref="SwapProbability"/>.</param>
    /// <exception cref="ArgumentException">
    /// The bounds are invalid for the length of the parents. See
    /// <see cref="BoundedRealVectorSearchSpace.ThrowIfInvalidBounds"/>.
    /// </exception>
    public static (RealVector Child1, RealVector Child2) Cross(
        RealVector parent1, RealVector parent2, IRandomNumberGenerator random, RealVector minimum, RealVector maximum,
        double eta, double variableProbability, double exchangeProbability, double swapProbability)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(parent1.Count, minimum, maximum);

        return CrossValidated(parent1, parent2, random, minimum, maximum, eta, variableProbability, exchangeProbability, swapProbability);
    }

    // Single-child path for CrossParents: consumes the exact same random draws in the exact same order, computes only
    // the chosen side's spread, clamps in place, and skips allocating or clamping the discarded second child.
    private static RealVector CrossFirstChildValidated(
        RealVector parent1, RealVector parent2, IRandomNumberGenerator random, RealVector minimum, RealVector maximum,
        double eta, double variableProbability, double exchangeProbability, double swapProbability)
    {
        var variableSwapProbability = random.NextBool(exchangeProbability) ? swapProbability : 0.0;
        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var minSpan = minimum.AsSpan();
        var maxSpan = maximum.AsSpan();
        var scalarMin = minSpan.Length == 1;
        var scalarMax = maxSpan.Length == 1;
        var negEtaPlus1 = -(eta + 1.0);
        var invEtaPlus1 = 1.0 / (eta + 1.0);

        var child1 = new double[p1.Length];
        for (var i = 0; i < child1.Length; i++)
        {
            var value1 = p1[i];
            var value2 = p2[i];
            var low = scalarMin ? minSpan[0] : minSpan[i];
            var high = scalarMax ? maxSpan[0] : maxSpan[i];
#pragma warning disable S1244 // exact comparison is the intended semantics here
            if (low == high)
            {
                child1[i] = ClampValue(value1, low, high);
                continue;
            }
#pragma warning restore S1244

            var crosses = random.NextDouble() < variableProbability;
            if (!crosses || Math.Abs(value1 - value2) <= MinimumParentDistance)
            {
                child1[i] = ClampValue(value1, low, high);
                continue;
            }

            var lower = Math.Min(value1, value2);
            var upper = Math.Max(value1, value2);
            var distance = upper - lower;

            // Draw spreadDraw then swaps in the exact same RNG order as CrossValidated, then evaluate only the kept side.
            var spreadDraw = random.NextDouble();
            var swaps = random.NextDouble() < variableSwapProbability;
            var value = swaps
                ? ComputeSideChild(lower, upper, high, upper, distance, negEtaPlus1, invEtaPlus1, spreadDraw, sign: 1.0)
                : ComputeSideChild(lower, upper, lower, low, distance, negEtaPlus1, invEtaPlus1, spreadDraw, sign: -1.0);

            child1[i] = ClampValue(value, low, high);
        }

        return RealVector.FromOwnedArray(child1);
    }

    private static (RealVector Child1, RealVector Child2) CrossValidated(
        RealVector parent1, RealVector parent2, IRandomNumberGenerator random, RealVector minimum, RealVector maximum,
        double eta, double variableProbability, double exchangeProbability, double swapProbability)
    {
        var variableSwapProbability = random.NextBool(exchangeProbability) ? swapProbability : 0.0;
        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var minSpan = minimum.AsSpan();
        var maxSpan = maximum.AsSpan();
        var scalarMin = minSpan.Length == 1;
        var scalarMax = maxSpan.Length == 1;
        var negEtaPlus1 = -(eta + 1.0);
        var invEtaPlus1 = 1.0 / (eta + 1.0);

        var child1 = new double[p1.Length];
        var child2 = new double[p2.Length];
        for (var i = 0; i < child1.Length; i++)
        {
            var value1 = p1[i];
            var value2 = p2[i];
            var low = scalarMin ? minSpan[0] : minSpan[i];
            var high = scalarMax ? maxSpan[0] : maxSpan[i];
#pragma warning disable S1244 // exact comparison is the intended semantics here
            if (low == high)
            {
                child1[i] = ClampValue(value1, low, high);
                child2[i] = ClampValue(value2, low, high);
                continue;
            }
#pragma warning restore S1244

            var crosses = random.NextDouble() < variableProbability;
            if (!crosses || Math.Abs(value1 - value2) <= MinimumParentDistance)
            {
                child1[i] = ClampValue(value1, low, high);
                child2[i] = ClampValue(value2, low, high);
                continue;
            }

            var lower = Math.Min(value1, value2);
            var upper = Math.Max(value1, value2);
            var distance = upper - lower;

            // Both sides share one draw, but each side limits its spread by the distance to its own bound.
            var spreadDraw = random.NextDouble();
            var lowerChild = ComputeSideChild(lower, upper, lower, low, distance, negEtaPlus1, invEtaPlus1, spreadDraw, sign: -1.0);
            var upperChild = ComputeSideChild(lower, upper, high, upper, distance, negEtaPlus1, invEtaPlus1, spreadDraw, sign: 1.0);

            // Unswapped, the first child takes the lower side, whatever the order of the parents.
            var swaps = random.NextDouble() < variableSwapProbability;
            var c1 = swaps ? upperChild : lowerChild;
            var c2 = swaps ? lowerChild : upperChild;
            child1[i] = ClampValue(c1, low, high);
            child2[i] = ClampValue(c2, low, high);
        }

        return (RealVector.FromOwnedArray(child1), RealVector.FromOwnedArray(child2));
    }

    private static double ComputeSideChild(
        double lower, double upper, double a, double b, double distance,
        double negEtaPlus1, double invEtaPlus1, double spreadDraw, double sign)
    {
        var beta = 1.0 + (2.0 * RatioToDistance(a, b, lower, upper));
        var spread = SpreadOrNone(CalcBetaQ(beta, negEtaPlus1, invEtaPlus1, spreadDraw));
        return SpreadFromMidpoint(lower, upper, sign * spread, distance);
    }

    private static double ClampValue(double value, double low, double high)
    {
        if (value < low)
            return low;
        return value > high ? high : value;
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

    private static double CalcBetaQ(double beta, double negEtaPlus1, double invEtaPlus1, double rv)
    {
        var alpha = 2.0 - Math.Pow(beta, negEtaPlus1);
        return rv <= 1.0 / alpha
            ? Math.Pow(rv * alpha, invEtaPlus1)
            : Math.Pow(1.0 / (2.0 - (rv * alpha)), invEtaPlus1);
    }
}
