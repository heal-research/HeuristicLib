using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Selects candidates with a probability proportional to their quality.</summary>
/// <remarks>
/// Described as proportionate reproduction by Goldberg and Deb (1991), A Comparative Analysis of Selection Schemes Used
/// in Genetic Algorithms, Foundations of Genetic Algorithms.
/// </remarks>
[Configuration("ProportionalSelector")]
public record ProportionalSelector<TCandidate>
    : StatelessSelector<TCandidate>
{
    /// <summary>
    /// Whether a quality counts as its distance from the worst one in the population. Without windowing, negative
    /// qualities are rejected.
    /// </summary>
    public bool Windowing { get; init; } = true;

    public static Parameter<ProportionalSelector<TCandidate>, bool> WindowingParameter { get; } =
        new(nameof(Windowing), static selector => selector.Windowing, static (selector, value) => selector with { Windowing = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [WindowingParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireSingleObjective();
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        ProportionalSelector.Select(population, objective, count, random, Windowing);
}

public static class ProportionalSelector
{
    public static ProportionalSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, bool windowing = true) => new() { Windowing = windowing };

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, bool windowing = true)
    {
        var singleObjective = objective.Directions.Length == 1 ? objective.Directions[0] : throw new InvalidOperationException("Proportional selection requires a single objective.");
        // prepare qualities
        // The list holds each fitness until it is turned into a share of the wheel below, in place.
        // The window is taken over the ordered values only. NaN is the worst possible value, and including it would
        // make every selection weight NaN rather than just its own.
        var popCount = population.Count;
        var rentedList = StackAllocation.Fits<double>(popCount) ? null : ArrayPool<double>.Shared.Rent(popCount);
        try
        {
            Span<double> list = rentedList is not null ? rentedList.AsSpan(0, popCount) : stackalloc double[popCount];
            double minQuality = double.PositiveInfinity, maxQuality = double.NegativeInfinity;
            for (var i = 0; i < popCount; i++)
            {
                var objectiveVector = population[i].ObjectiveVector;
                if (objectiveVector.Count != 1)
                {
                    throw new InvalidOperationException("Proportional selection requires a single objective.");
                }

                var val = list[i] = objectiveVector[0];
                if (double.IsNaN(val))
                {
                    continue;
                }

                minQuality = Math.Min(minQuality, val);
                maxQuality = Math.Max(maxQuality, val);
            }

            var hasPositiveInfinity = false;
            var maxShare = 0.0;
            if (minQuality > maxQuality)
            {
                // Every fitness was NaN, so nothing can be ranked and the draw falls back to a uniform one.
                list.Fill(1.0);
                maxShare = popCount > 0 ? 1.0 : 0.0;
            }
#pragma warning disable S1244 // exact comparison is the intended semantics here
            else if (minQuality == maxQuality || Math.Abs(minQuality - maxQuality) < double.Epsilon)
#pragma warning restore S1244
            {
                for (var i = 0; i < popCount; i++)
                {
                    var share = double.IsNaN(list[i]) ? 0.0 : 1.0;
                    list[i] = share;
                    maxShare = Math.Max(maxShare, share);
                }
            }
            else if (windowing)
            {
                // A finite window wider than the double range is taken at half scale, which keeps the ratios of the shares.
                var scale = double.IsFinite(minQuality) && double.IsFinite(maxQuality)
                    && double.IsInfinity(maxQuality - minQuality)
                    ? 0.5
                    : 1.0;
                var scaledBound = (singleObjective == ObjectiveDirection.Maximize ? minQuality : maxQuality) * scale;
                var maximize = singleObjective == ObjectiveDirection.Maximize;
                for (var i = 0; i < popCount; i++)
                {
                    var fitness = list[i] * scale;
                    var quality = maximize ? fitness - scaledBound : scaledBound - fitness;

                    // NaN, and the equal infinities that a window of infinite width subtracts to NaN, both describe a
                    // candidate at the worst end of the population. It gets no share of the wheel.
                    var share = double.IsNaN(quality) ? 0.0 : quality;
                    list[i] = share;
                    if (double.IsPositiveInfinity(share))
                        hasPositiveInfinity = true;
                    maxShare = Math.Max(maxShare, share);
                }
            }
            else
            {
                if (minQuality < 0.0)
                {
                    throw new InvalidOperationException("Proportional selection without windowing does not work with quality values < 0.");
                }

                // When twice a finite maximum overflows, the maximum minus half of each fitness is the same weighting at half scale.
                var halve = singleObjective == ObjectiveDirection.Minimize
                    && double.IsFinite(maxQuality)
                    && double.IsInfinity(maxQuality * 2);
                var limit = halve ? maxQuality : Math.Min(maxQuality * 2, double.MaxValue);
                var scale = halve ? 0.5 : 1.0;
                var minimize = singleObjective == ObjectiveDirection.Minimize;
                for (var i = 0; i < popCount; i++)
                {
                    var fitness = list[i] * scale;
                    var quality = minimize ? limit - fitness : fitness;

                    // An infinitely bad fitness drives the minimized form below zero, which is not a share of anything.
                    var share = double.IsNaN(quality) ? 0.0 : Math.Max(0.0, quality);
                    list[i] = share;
                    if (double.IsPositiveInfinity(share))
                        hasPositiveInfinity = true;
                    maxShare = Math.Max(maxShare, share);
                }
            }

            // Proportional selection is undefined once a share is infinite. In the limit the infinite entries take the
            // whole wheel, so the draw is restricted to them and spread uniformly.
            if (hasPositiveInfinity)
            {
                maxShare = 1.0;
                for (var i = 0; i < popCount; i++)
                {
                    list[i] = double.IsPositiveInfinity(list[i]) ? 1.0 : 0.0;
                }
            }

            // Rescale by the largest share and turn the shares into running totals. Shares derived from very large
            // fitnesses otherwise sum to infinity, and an infinite sum turns the draw itself into infinity or NaN.
            var qualitySum = 0.0;
            if (maxShare > 0.0 && double.IsFinite(maxShare))
            {
                for (var i = 0; i < popCount; i++)
                {
                    qualitySum += list[i] / maxShare;
                    list[i] = qualitySum;
                }
            }
            else
            {
                for (var i = 0; i < popCount; i++)
                {
                    qualitySum += list[i];
                    list[i] = qualitySum;
                }
            }

            var selected = new EvaluatedCandidate<TCandidate>[count];
            for (var i = 0; i < selected.Length; i++)
            {
                var selectedQuality = random.NextDouble() * qualitySum;

                // Find the first running total above the draw, or the last entry. The comparison has to be inclusive: a
                // candidate with no share repeats the previous total and must be stepped over. Each step halves the range
                // that holds the total and adds the comparison instead of branching on it, which avoids a mispredicted jump.
                var index = 0;
                for (var length = popCount; length > 1; length -= length / 2)
                {
                    var half = length / 2;
                    index += (list[index + half] <= selectedQuality ? 1 : 0) * half;
                }

                index += list[index] <= selectedQuality ? 1 : 0;
                selected[i] = population[Math.Min(index, popCount - 1)];
            }

            return selected;
        }
        finally
        {
            if (rentedList is not null)
                ArrayPool<double>.Shared.Return(rentedList);
        }
    }
}
