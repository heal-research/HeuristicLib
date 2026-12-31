using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Fills each selection with several selectors, each supplying its share of the parent pairs.</summary>
/// <remarks>
/// Every selector is called with its number of candidates, so a pair always comes from one selector. The number follows
/// the weights up to one pair, which is rounded at random so that small selections keep the shares on average.
/// <para>
/// When a selector supplies fewer candidates than its share, the others are called again to fill the rest by their
/// weights, and may return members they already selected. When all of them run out, single candidates left over from
/// incomplete pairs follow at the end, and the result can be smaller than requested.
/// </para>
/// </remarks>
[Configuration("MixedSelector")]
public sealed record MixedSelector<TCandidate> : MultiOperator<Selection, TCandidate>
{
    public MixedSelector(IReadOnlyList<IOperator<Selection, TCandidate>> childOperators) : base(childOperators)
    {
    }

    /// <summary>The relative share of each selector, expected to be finite and nonnegative. An empty collection gives all the same share.</summary>
    /// <remarks>Zero, negative and NaN weights never select. Without any positive weight, all selectors get the same share.</remarks>
    public ValueArray<double> Weights { get; init; }

    public static Parameter<MixedSelector<TCandidate>, ValueArray<double>> WeightsParameter { get; } =
        new(nameof(Weights), static owner => owner.Weights, static (owner, value) => owner with { Weights = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [WeightsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireWeightedChoice(ChildOperators, ChildOperatorsParameter, Weights, WeightsParameter);
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor([.. ChildOperators.Select((child, index) => new Source(index, scope.Resolve(child), Weights.IsEmpty ? 1 : Weights[index]))]);

    private sealed record Source(int Index, ISelectionExecutor<TCandidate> Selector, double Weight);

    private sealed class Executor : SelectionExecutor<TCandidate>
    {
        private readonly ImmutableArray<Source> sources;

        public Executor(ImmutableArray<Source> all)
        {
            // An infinite weight takes everything, as it does for a random choice.
            var infinite = all.RemoveAll(source => !double.IsPositiveInfinity(source.Weight));
            var positive = all.RemoveAll(source => !(source.Weight > 0));
            if (infinite.IsEmpty && !positive.IsEmpty)
                sources = positive;
            else
                sources = [.. (infinite.IsEmpty ? all : infinite).Select(source => source with { Weight = 1 })];
        }

        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, int count, IRandomNumberGenerator random)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            var selected = new List<EvaluatedCandidate<TCandidate>>(count + 1);
            var unpaired = new List<EvaluatedCandidate<TCandidate>>();
            var available = sources;
            var round = 0;
            while (selected.Count < count && available.Length > 0)
            {
                var roundRandom = random.Fork(round++);
                var pairs = Split(available, (count - selected.Count + 1) / 2, roundRandom.NextDouble());
                var exhausted = new HashSet<Source>();
                foreach (var (source, requested) in available.Zip(pairs, (source, share) => (source, 2 * share)).Where(part => part.Item2 > 0))
                {
                    var part = source.Selector.Select(population, requested, roundRandom.Fork(source.Index));
                    if (part.Count < requested)
                        exhausted.Add(source);
                    // An unpaired last candidate would shift every later pair.
                    var paired = Math.Min(part.Count - (part.Count % 2), requested);
                    selected.AddRange(part.Take(paired));
                    unpaired.AddRange(part.Take(requested).Skip(paired));
                }

                available = available.RemoveRange(exhausted);
            }

            selected.AddRange(unpaired);
            return selected.Count > count ? selected[..count] : selected;
        }

        // The offset moves all limits between the shares together, so each share is rounded up or down and the sum stays exact.
        private static int[] Split(ImmutableArray<Source> sources, int pairs, double offset)
        {
            var largest = sources.Max(source => source.Weight);
            var total = sources.Sum(source => source.Weight / largest);
            var shares = new int[sources.Length];
            var sum = 0.0;
            var assigned = 0;
            for (var i = 0; i < shares.Length; i++)
            {
                sum += sources[i].Weight / largest;
                var limit = i == shares.Length - 1 ? pairs : Math.Min((int)Math.Floor((sum / total * pairs) + offset), pairs);
                shares[i] = limit - assigned;
                assigned = limit;
            }

            return shares;
        }
    }
}

public static class MixedSelector
{
    public static MixedSelector<TCandidate> Create<TCandidate>(params IReadOnlyList<IOperator<Selection, TCandidate>> selectors) => new(selectors);

    public static MixedSelector<TCandidate> Create<TCandidate>(IReadOnlyList<IOperator<Selection, TCandidate>> selectors, IReadOnlyList<double> weights) =>
        new(selectors) { Weights = weights.ToValueArray() };
}

public static class MixedSelectorExtensions
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        /// <summary>
        /// Lets another selector supply a share of the parent pairs, expected in <c>[0, 1]</c>. On a mixed selector it is
        /// added to the list, and the selectors already there divide the rest as before.
        /// </summary>
        /// <remarks>
        /// <c>a.MixedWith(b, 0.5).MixedWith(c, 0.2)</c> therefore gives <c>a</c> and <c>b</c> 0.4 each. Use
        /// <see cref="MixedSelector.Create{TCandidate}(IReadOnlyList{IOperator{Selection, TCandidate}}, IReadOnlyList{double})"/>
        /// to keep a mixed selector as one entry of another. It also stays one entry when its weights or the share are not
        /// proportions.
        /// </remarks>
        public MixedSelector<TCandidate> MixedWith(IOperator<Selection, TCandidate> other, double share)
        {
            if (selector is MixedSelector<TCandidate> mixed && share is >= 0 and <= 1)
            {
                IReadOnlyList<double> present = mixed.Weights.IsEmpty ? [.. mixed.ChildOperators.Select(_ => 1.0)] : mixed.Weights;
                var total = present.Sum();
                if (present.Count == mixed.ChildOperators.Count && present.All(weight => weight >= 0) && total > 0 && double.IsFinite(total))
                    return MixedSelector.Create([.. mixed.ChildOperators, other], [.. present.Select(weight => weight / total * (1 - share)), share]);
            }

            double[] weights = WeightedRouter.RateWeights(share);
            return MixedSelector.Create([selector, other], [weights[1], weights[0]]);
        }
    }
}
