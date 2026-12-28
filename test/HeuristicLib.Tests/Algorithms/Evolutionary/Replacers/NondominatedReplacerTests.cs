using HEAL.HeuristicLib.BoolVectors;

namespace HEAL.HeuristicLib.Tests.Evolutionary.Replacers;

public class NondominatedReplacerTests
{
    private static EvaluatedCandidate<string> Named(string name, params double[] objectives) =>
        EvaluatedCandidate.From(name, new ObjectiveVector(objectives));

    // The previous front is a (0, 4), b (2, 2) and c (4, 0), all minimized.
    // Partitions of one offspring: dominated, incomparable, dominating one, dominating all, and equal to one, which it
    // replaces.
    [Theory]
    [InlineData(3, 3, new[] { "a", "b", "c" })]
    [InlineData(1, 3, new[] { "a", "b", "c", "new" })]
    [InlineData(2, 1, new[] { "a", "c", "new" })]
    [InlineData(0, 0, new[] { "new" })]
    [InlineData(2, 2, new[] { "a", "c", "new" })]
    public void Replace_KeepsWhatNothingDominates(double first, double second, string[] expected)
    {
        var result = NondominatedReplacer.Replace(
            [Named("a", 0, 4), Named("b", 2, 2), Named("c", 4, 0)], [Named("new", first, second)], MultiObjective.Minimize(2));

        result.Select(candidate => candidate.Candidate).Order().ShouldBe(expected);
    }

    [Fact]
    public void Replace_ComparesThePreviousCandidatesAndTheOffspringAmongThemselves()
    {
        var result = NondominatedReplacer.Replace(
            [Named("old", 1, 1), Named("dominated", 2, 2), Named("newer", 1, 1)],
            [Named("offspring", 0, 3), Named("worse", 0, 4), Named("last", 0, 3)],
            MultiObjective.Minimize(2));

        result.Select(candidate => candidate.Candidate).Order().ShouldBe(["last", "newer"]);
    }

    // Few distinct values make ties, equal vectors and undefined values frequent.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Replace_OfRandomCandidates_KeepsTheNewestOfThoseThatNothingDominates(int objectiveCount)
    {
        double[] values = [double.NaN, double.PositiveInfinity, double.NegativeInfinity, -0.0, 0.0, 1, 2, 3];
        var random = RandomNumberGenerator.Create(1);
        for (var trial = 0; trial < 500; trial++)
        {
            var objective = MultiObjective.Create(random.NextInts(objectiveCount, 2).Select(value => value == 1).ToArray());
            var candidates = Enumerable.Range(0, random.NextInt(15))
                .Select(age => EvaluatedCandidate.From(
                    age, new ObjectiveVector(random.NextInts(objectiveCount, values.Length).Select(value => values[value]).ToArray())))
                .ToArray();
            var previousCount = random.NextInt(candidates.Length, inclusiveHigh: true);

            var result = NondominatedReplacer.Replace(candidates[..previousCount], candidates[previousCount..], objective);

            var expected = candidates.Where(candidate => !candidates.Any(other =>
                other.ObjectiveVector.Dominates(candidate.ObjectiveVector, objective)
                || (other.Candidate > candidate.Candidate && other.ObjectiveVector.IsEqualTo(candidate.ObjectiveVector, objective))));
            result.Select(candidate => candidate.Candidate).Order()
                .ShouldBe(expected.Select(candidate => candidate.Candidate), $"trial {trial}");
        }
    }

    [Fact]
    public void Replace_WithoutCandidates_KeepsNone()
    {
        NondominatedReplacer.Replace<string>([], [], MultiObjective.Minimize(2)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Replace_WithOnlyOnePopulation_KeepsItsNondominatedCandidates(bool isPrevious)
    {
        EvaluatedCandidate<string>[] population = [Named("a", 0, 1), Named("dominated", 1, 1), Named("b", 1, 0)];

        var result = NondominatedReplacer.Replace(isPrevious ? population : [], isPrevious ? [] : population, MultiObjective.Minimize(2));

        result.Select(candidate => candidate.Candidate).Order().ShouldBe(["a", "b"]);
    }

    // The previous front is a (1, 2) and b (infinity, 1), all minimized. An undefined value is worse than any other, also
    // than infinity, and equal to another undefined one.
    // Partitions of one offspring: undefined or infinite and dominated, undefined but best in the other objective, negative
    // infinity dominating one and both, and equal to an infinite one, which it replaces.
    [Theory]
    [InlineData(double.NaN, 2, new[] { "a", "b" })]
    [InlineData(double.NaN, 1, new[] { "a", "b" })]
    [InlineData(double.NaN, double.NaN, new[] { "a", "b" })]
    [InlineData(double.PositiveInfinity, 2, new[] { "a", "b" })]
    [InlineData(double.NaN, 0, new[] { "a", "b", "new" })]
    [InlineData(double.NegativeInfinity, 2, new[] { "b", "new" })]
    [InlineData(double.NegativeInfinity, 1, new[] { "new" })]
    [InlineData(double.PositiveInfinity, 1, new[] { "a", "new" })]
    public void Replace_RanksUndefinedValuesLast(double first, double second, string[] expected)
    {
        var result = NondominatedReplacer.Replace(
            [Named("a", 1, 2), Named("b", double.PositiveInfinity, 1)], [Named("new", first, second)], MultiObjective.Minimize(2));

        result.Select(candidate => candidate.Candidate).Order().ShouldBe(expected);
    }

    [Fact]
    public void Replace_OfEquallyUndefinedCandidates_KeepsTheNewest()
    {
        var result = NondominatedReplacer.Replace([Named("a", double.NaN, 0)], [Named("b", double.NaN, 0)], MultiObjective.Minimize(2));

        result.Select(candidate => candidate.Candidate).ShouldBe(["b"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    public void Replace_IgnoresTheRequestedCount(int count)
    {
        var result = new NondominatedReplacer<string>().Replace(
            [Named("a", 0, 1)], [Named("b", 1, 0)], MultiObjective.Minimize(2), count, RandomNumberGenerator.NoRandom);

        result.Select(candidate => candidate.Candidate).Order().ShouldBe(["a", "b"]);
    }

    [Fact]
    public void Replace_WithASingleObjective_KeepsTheNewestOfTheBest()
    {
        var result = NondominatedReplacer.Replace([Named("a", 1), Named("b", 2)], [Named("c", 1), Named("d", 3)], SingleObjective.Minimize);

        result.Select(candidate => candidate.Candidate).ShouldBe(["c"]);
    }

    [Fact]
    public void Replace_FollowsTheObjectiveDirections()
    {
        var result = NondominatedReplacer.Replace(
            [Named("a", 1, 1)], [Named("b", 0, 2)], MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize));

        result.Select(candidate => candidate.Candidate).ShouldBe(["b"]);
    }

    // The leading ones and trailing zeros of six bits have a front of seven points, one for each number of leading ones.
    private static readonly FuncProblem<BoolVector, BoolVectorSearchSpace> Problem = FuncProblem.Create(
        (BoolVector bits) => new ObjectiveVector(bits.TakeWhile(bit => bit).Count(), bits.Reverse().TakeWhile(bit => !bit).Count()),
        new BoolVectorSearchSpace(6), MultiObjective.Maximize(2));

    [Fact]
    public void SimpleMultiObjectiveOptimizer_GrowsItsArchiveOverTheFront()
    {
        var algorithm = NSGA2.For(
            Problem, new RandomBoolVectorCreator(), SelectFirstParentCrossover.For(Problem), new BitFlipMutator(),
            selector: RandomSelector.For(Problem), replacer: NondominatedReplacer.For(Problem),
            populationSize: 1, maximumGenerations: 3000, mutationRate: 1);

        var states = algorithm
            .RunStreaming(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .ToBlockingEnumerable(TestContext.Current.CancellationToken)
            .ToArray();

        states[0].Population.EvaluatedCandidates.Count.ShouldBe(1);
        states.ShouldAllBe(state => state.Population.EvaluatedCandidates.Count <= 7);
        states[^1].Population.EvaluatedCandidates.Count.ShouldBe(7);
        states[^1].Population.EvaluatedCandidates
            .Select(member => member.ObjectiveVector[0] + member.ObjectiveVector[1])
            .Distinct().ShouldBe([6]);
    }
}
