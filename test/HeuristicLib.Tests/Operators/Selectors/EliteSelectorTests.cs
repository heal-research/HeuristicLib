using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public class EliteSelectorTests
{
    // The requested count and the available population both cap elite selection.
    public static TheoryData<int, int, string[], int?> EliteCounts => new()
    {
        { -1, 3, ["worst", "worst", "worst"], 3 },
        { 0, 3, ["worst", "worst", "worst"], 3 },
        { 1, 3, ["best", "worst", "worst"], 2 },
        { 2, 3, ["best", "middle", "worst"], 1 },
        { 3, 3, ["best", "middle", "worst"], null },
        { 4, 3, ["best", "middle", "worst"], null },
        { 4, 2, ["best", "middle"], null },
        { 4, 4, ["best", "middle", "worst", "worst"], 1 },
        { 1, 0, [], null },
    };

    [Theory]
    [MemberData(nameof(EliteCounts))]
    public void Select_TakesTheBestAvailableElitesAndRequestsOnlyTheRemainingPlaces(
        int elites, int count, string[] expected, int? expectedChildCount)
    {
        var requestedCounts = new List<int>();
        var child = new RecordingSelector(requestedCounts.Add);

        var selected = Select(child, elites, count);

        selected.Select(candidate => candidate.Candidate).ShouldBe(expected);
        requestedCounts.ShouldBe(expectedChildCount is int remaining ? [remaining] : []);
    }

    // elites as a share of the request, not of the 3 candidates: none for NaN or share <= 0; rounded up for share > 0,
    // capped by the request and by the population
    [Theory]
    [InlineData(double.NaN, 4, new[] { "worst", "worst", "worst", "worst" }, 4)]
    [InlineData(-0.5, 4, new[] { "worst", "worst", "worst", "worst" }, 4)]
    [InlineData(0.0, 4, new[] { "worst", "worst", "worst", "worst" }, 4)]
    [InlineData(0.05, 1, new[] { "best" }, null)]
    [InlineData(0.5, 2, new[] { "best", "worst" }, 1)]
    [InlineData(0.5, 4, new[] { "best", "middle", "worst", "worst" }, 2)]
    [InlineData(1.0, 2, new[] { "best", "middle" }, null)]
    [InlineData(1.0, 4, new[] { "best", "middle", "worst", "worst" }, 1)]
    [InlineData(double.PositiveInfinity, 2, new[] { "best", "middle" }, null)]
    [InlineData(0.5, 0, new string[0], null)]
    public void Select_TakesAShareOfTheRequestedCount(double share, int count, string[] expected, int? expectedChildCount)
    {
        var requestedCounts = new List<int>();

        var selected = Select(new RecordingSelector(requestedCounts.Add), share, count);

        selected.Select(candidate => candidate.Candidate).ShouldBe(expected);
        requestedCounts.ShouldBe(expectedChildCount is int remaining ? [remaining] : []);
    }

    [Fact]
    public void Construction_WithoutElites_TakesOneElite()
    {
        var child = new RandomSelector<string>();

        new EliteSelector<string>(child).Elites.ShouldBe(1);
        EliteSelector.Create(child).Elites.ShouldBe(1);
        child.CombinedWithElites().Elites.ShouldBe(1);
    }

    [Fact]
    public void Select_WithoutElites_NeedsNoTotalOrder()
    {
        var requestedCounts = new List<int>();
        var child = new RecordingSelector(requestedCounts.Add);

        var selected = Select(child, 0, 2, MultiObjective.Minimize(2));

        selected.Select(candidate => candidate.Candidate).ShouldBe(["worst", "worst"]);
        requestedCounts.ShouldBe([2]);
    }

    private static IReadOnlyList<EvaluatedCandidate<string>> Select(RecordingSelector childSelector, CountOrFraction elites, int count, ObjectiveDirections? objective = null)
    {
        var population = new[]
        {
            EvaluatedCandidate.From("middle", new ObjectiveVector(1)),
            EvaluatedCandidate.From("best", new ObjectiveVector(0)),
            EvaluatedCandidate.From("worst", new ObjectiveVector(2))
        };

        var selector = new EliteSelector<string>(childSelector) { Elites = elites };
        var problem = FuncProblem.Create(static (string _) => 0.0, HEAL.HeuristicLib.Tests.TestSupport.Mocks.DummySearchSpace<string>.Instance, objective ?? SingleObjective.Minimize);
        var executor = ResolutionScope.Create().Resolve<string, ISearchSpace<string>, IProblem<string, ISearchSpace<string>>>(selector, problem);

        return executor.Select(population, count, new SequenceRandomNumberGenerator());
    }

    /// <summary>
    /// Records every requested count so the tests can assert that the child is asked only for the places that
    /// actually remain, and is not called at all when none do.
    /// </summary>
    private sealed record RecordingSelector(Action<int> RecordRequestedCount) : StatelessSelector<string>
    {
        public override IReadOnlyList<EvaluatedCandidate<string>> Select(IReadOnlyList<EvaluatedCandidate<string>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            RecordRequestedCount(count);
            return [.. Enumerable.Repeat(population[^1], count)];
        }
    }
}
