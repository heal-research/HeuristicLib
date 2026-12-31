using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public sealed class MixedSelectorTests
{
    private static double[] Select(IOperator<Selection, RealVector> selector, int count, int seed, params double[] population) =>
        Scope().Resolve(selector).Select(Members(population), count, Rng(seed)).Numbers();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void EachSelector_SuppliesItsShareInEveryCall(int seed)
    {
        var selected = Select(new Fixed(1).MixedWith(new Fixed(2), 0.3), 200, seed, 0);

        selected.Length.ShouldBe(200);
        selected.Count(value => value > 1.5).ShouldBe(60);
    }

    [Fact]
    public void SmallSelections_KeepTheSharesOnAverage()
    {
        // One pair per call, as an algorithm with a single offspring requests.
        var selector = new Fixed(1).MixedWith(new Fixed(2), 0.1);

        var fromSecond = Enumerable.Range(0, 5000).Count(seed => Select(selector, 2, seed, 0)[0] > 1.5);

        fromSecond.ShouldBeInRange(425, 575);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(51)]
    [InlineData(100)]
    public void Pairs_StayTogether(int count)
    {
        // Each selector returns pairs of a number and its negative. The third runs out after an odd number.
        var selector = MixedSelector.Create([new Pairs(1), new Pairs(2), new Limited(5)], [1, 1, 1]);

        for (var seed = 0; seed < 50; seed++)
        {
            var selected = Select(selector, count, seed, 0);
            selected.Length.ShouldBe(count);
            selected.Chunk(2).Where(pair => pair.Length == 2).ShouldAllBe(pair => Math.Abs(pair.Sum()) < 0.1);
        }
    }

    [Fact]
    public void ASelectorThatRunsOut_IsFilledUpByTheOthers()
    {
        // The best selector returns each of the three members once. Two of them make a pair.
        var selected = Select(new Fixed(7).MixedWith(new BestSelector<RealVector>(), 0.5), 100, 1, 3, 1, 2);

        selected.Length.ShouldBe(100);
        // It follows the first selector's half.
        selected[50..52].ShouldBe([1, 2]);
        selected[..50].Concat(selected[52..]).Distinct().ShouldBe([7]);
    }

    [Fact]
    public void WhenAllRunOut_TheResultIsSmaller()
    {
        Select(MixedSelector.Create(new BestSelector<RealVector>(), new WorstSelector<RealVector>()), 100, 1, 1, 2, 3, 4).ShouldBe([1, 2, 3, 4, 4, 3, 2, 1]);
    }

    [Theory]
    [InlineData(1, new double[] { 1 }, new double[] { 1 })]
    [InlineData(3, new double[] { 3, 1, 2 }, new double[] { 1, 2, 3 })]
    [InlineData(5, new double[] { 3, 1, 2 }, new double[] { 1, 2, 3 })]
    [InlineData(1, new double[] { 3, 1, 2 }, new double[] { 1 })]
    public void ALastCandidateWithoutAPartner_IsNotLost(int count, double[] population, double[] expected)
    {
        Select(MixedSelector.Create(new BestSelector<RealVector>()), count, 1, population).ShouldBe(expected);
    }

    [Fact]
    public void CandidatesWithoutAPartner_FollowAfterTheCompletePairs()
    {
        // Both run out after three members, so their third ones are left over.
        Select(MixedSelector.Create(new BestSelector<RealVector>(), new WorstSelector<RealVector>()), 8, 1, 1, 2, 3).ShouldBe([1, 2, 3, 2, 3, 1]);
    }

    [Fact]
    public void AZeroWeight_NeverSelects()
    {
        Select(new Fixed(1).MixedWith(new Fixed(2), 0), 100, 1, 0).Distinct().ShouldBe([1]);
        Select(new Fixed(1).MixedWith(new Fixed(2), 1), 100, 1, 0).Distinct().ShouldBe([2]);
        // Not even when the other one runs out.
        Select(MixedSelector.Create([new Limited(4), new Fixed(2)], [1, 0]), 100, 1, 0).Length.ShouldBe(4);
    }

    [Fact]
    public void MixedWith_OnAMixedSelector_AddsToItsListAndKeepsTheOtherProportions()
    {
        var mixed = new Fixed(1).MixedWith(new Fixed(2), 0.25).MixedWith(new Fixed(3), 0.2);

        mixed.ChildOperators.ShouldBe([new Fixed(1), new Fixed(2), new Fixed(3)]);
        var selected = Select(mixed, 200, 1, 0);
        selected.CountBy(value => Math.Round(value)).ToDictionary().ShouldBe(new Dictionary<double, int> { [1] = 120, [2] = 40, [3] = 40 }, ignoreOrder: true);
    }

    [Fact]
    public void MixedWith_OnEqualShares_DividesTheRestEqually()
    {
        MixedSelector.Create(new Fixed(1), new Fixed(2)).MixedWith(new Fixed(3), 0.5)
            .ShouldBe(MixedSelector.Create([new Fixed(1), new Fixed(2), new Fixed(3)], [0.25, 0.25, 0.5]));
    }

    [Theory]
    [InlineData(0, new[] { 0.5, 0.5, 0.0 })]
    [InlineData(1, new[] { 0.0, 0.0, 1.0 })]
    public void MixedWith_AcceptsTheBoundariesOfAShare(double share, double[] expected)
    {
        MixedSelector.Create(new Fixed(1), new Fixed(2)).MixedWith(new Fixed(3), share).Weights.ShouldBe(expected);
    }

    [Theory]
    [InlineData(new[] { 1.0, -1.0 }, 0.5)]
    [InlineData(new[] { 0.0, 0.0 }, 0.5)]
    [InlineData(new[] { 1.0, double.NaN }, 0.5)]
    [InlineData(new[] { 1.0, double.PositiveInfinity }, 0.5)]
    [InlineData(new[] { 1.0 }, 0.5)]
    [InlineData(new[] { 1.0, 1.0 }, 1.5)]
    [InlineData(new[] { 1.0, 1.0 }, double.NaN)]
    public void MixedWith_KeepsAMixedSelectorWithoutProportionsAsOneEntry(double[] weights, double share)
    {
        var original = MixedSelector.Create([new Fixed(1), new Fixed(2)], weights);

        original.MixedWith(new Fixed(3), share).ChildOperators.ShouldBe([original, new Fixed(3)]);
    }

    private sealed record Fixed(double Value) : StatelessSelector<RealVector>
    {
        public override IReadOnlyList<EvaluatedCandidate<RealVector>> Select(IReadOnlyList<EvaluatedCandidate<RealVector>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            Members([.. Enumerable.Repeat(Value, count)]);
    }

    private sealed record Pairs(double Value) : StatelessSelector<RealVector>
    {
        public override IReadOnlyList<EvaluatedCandidate<RealVector>> Select(IReadOnlyList<EvaluatedCandidate<RealVector>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            Members([.. Enumerable.Range(0, count).Select(i => i % 2 == 0 ? Value : -Value)]);
    }

    private sealed record Limited(int Maximum) : StatelessSelector<RealVector>
    {
        public override IReadOnlyList<EvaluatedCandidate<RealVector>> Select(IReadOnlyList<EvaluatedCandidate<RealVector>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            Members([.. Enumerable.Range(0, Math.Min(count, Maximum)).Select(i => i % 2 == 0 ? 9.0 : -9.0)]);
    }
}
