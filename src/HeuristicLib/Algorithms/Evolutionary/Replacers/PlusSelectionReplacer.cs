using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Keeps the best candidates of the previous population and the offspring together.</summary>
/// <remarks>
/// Described as (μ + λ) selection by Schwefel (1981), Numerical Optimization of Computer Models, Wiley.
/// </remarks>
[Configuration("PlusSelectionReplacer")]
public sealed record PlusSelectionReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
    {
        return PlusSelectionReplacer.Replace(previousPopulation, offspringPopulation, objective, count);
    }
}

public static class PlusSelectionReplacer
{
    public static PlusSelectionReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation,
        IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation,
        ObjectiveDirections objective,
        int count)
    {
        var order = objective.GetRequiredTotalOrder();
        var prevCount = previousPopulation.Count;
        var offCount = offspringPopulation.Count;
        var total = prevCount + offCount;
        var take = Math.Min(count, total);
        if (take <= 0)
            return [];

        if (take == 1)
        {
            var best = prevCount > 0 ? previousPopulation[0] : offspringPopulation[0];
            for (var i = prevCount > 0 ? 1 : 0; i < prevCount; i++)
            {
                if (order.Compare(previousPopulation[i].ObjectiveVector, best.ObjectiveVector) < 0)
                    best = previousPopulation[i];
            }

            for (var i = prevCount > 0 ? 0 : 1; i < offCount; i++)
            {
                if (order.Compare(offspringPopulation[i].ObjectiveVector, best.ObjectiveVector) < 0)
                    best = offspringPopulation[i];
            }

            return [best];
        }

        var rentedItems = ArrayPool<EvaluatedCandidate<TCandidate>>.Shared.Rent(total);
        var rentedIndices = StackAllocation.Fits<int>(total) ? null : ArrayPool<int>.Shared.Rent(total);
        try
        {
            for (var i = 0; i < prevCount; i++)
                rentedItems[i] = previousPopulation[i];
            for (var i = 0; i < offCount; i++)
                rentedItems[prevCount + i] = offspringPopulation[i];

            Span<int> indices = rentedIndices is not null ? rentedIndices.AsSpan(0, total) : stackalloc int[total];
            for (var i = 0; i < total; i++)
                indices[i] = i;

            indices.Sort(new StableIndexComparer<TCandidate>(rentedItems, order));
            var result = new EvaluatedCandidate<TCandidate>[take];
            for (var i = 0; i < take; i++)
                result[i] = rentedItems[indices[i]];
            return result;
        }
        finally
        {
            ArrayPool<EvaluatedCandidate<TCandidate>>.Shared.Return(rentedItems, clearArray: true);
            if (rentedIndices is not null)
                ArrayPool<int>.Shared.Return(rentedIndices);
        }
    }

    private readonly struct StableIndexComparer<TCandidate>(
        EvaluatedCandidate<TCandidate>[] items,
        IComparer<ObjectiveVector> order) : IComparer<int>
    {
        public int Compare(int x, int y)
        {
            var cmp = order.Compare(items[x].ObjectiveVector, items[y].ObjectiveVector);
            return cmp != 0 ? cmp : x.CompareTo(y);
        }
    }
}
