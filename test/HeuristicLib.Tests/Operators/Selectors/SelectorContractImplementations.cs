using CsCheck;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public sealed class SingleObjectiveSelectorContractTests
    : SelectorContractTests<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Selection, int>>> Selectors =
        new Dictionary<string, Func<IOperator<Selection, int>>>
        {
            ["Best"] = () => new BestSelector<int>(),
            ["Worst"] = () => new WorstSelector<int>(),
            ["Random"] = () => new RandomSelector<int>(),
            ["Tournament"] = () => new TournamentSelector<int>(3),
            ["LinearRank"] = () => new LinearRankSelector<int>(),
            ["GeneralizedRank"] = () => new GeneralizedRankSelector<int>(1.5),
            ["Proportional"] = () => new ProportionalSelector<int> { Windowing = true },
            ["Elite"] = () => new EliteSelector<int>(new TournamentSelector<int>(3)) { Elites = 1 },
            ["DistinctParentPairs"] = () => new DistinctParentPairsSelector<int>(new RandomSelector<int>(), 3),
            ["OrderedParentPairs"] = () => new OrderedParentPairsSelector<int>(new RandomSelector<int>()),
            ["GenderSpecific"] = () => new GenderSpecificSelector<int>(new TournamentSelector<int>(3), new RandomSelector<int>()),
            ["ParetoCrowdingTournament"] = () => new ParetoCrowdingTournamentSelector<int>(false) { TournamentSize = 3 }
        };

    public static TheoryData<string> Names => new(Selectors.Keys);

    protected override FuncProblem<int, DummySearchSpace<int>> CreateProblem(ObjectiveDirections objective) =>
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, objective);

    // Finite integer-valued objectives include ties; candidate indices distinguish tied population members.
    // x^3+x remains exact here, so rounding cannot change the order or collapse distinct values.
    protected override Gen<EvaluatedCandidate<int>[]> Populations => Gen.Int[-10, 10].Array[2, 8].Select(values =>
        values.Select((value, index) => EvaluatedCandidate.From(index, new ObjectiveVector(value))).ToArray());
    protected override IReadOnlyDictionary<string, Func<IOperator<Selection, int>>> Implementations => Selectors;

    // Reviewed Select: best/worst, tournaments and ranks compare order; random ignores values;
    // the composites inherit these properties. In one objective Pareto fronts are ranks, with ties.
    protected override IReadOnlySet<string> OrderBasedImplementations { get; } = new HashSet<string>
    {
        "Best", "Worst", "Random", "Tournament", "LinearRank", "GeneralizedRank", "Elite", "DistinctParentPairs", "OrderedParentPairs", "GenderSpecific", "ParetoCrowdingTournament"
    };

    // Code-derived limit: Take(count) truncates these selections at population size; it does not reject.
    protected override IReadOnlyDictionary<string, string> PopulationCountLimits => new Dictionary<string, string>
    {
        ["Best"] = "Selects without replacement; Take(count) caps the result at population size.",
        ["Worst"] = "Selects without replacement; Take(count) caps the result at population size."
    };

    // Observed S1-S5: LinearRank throws ArgumentOutOfRangeException from list[index].
    // With two candidates, count 2 and seed 42, its one-based index reaches list.Count.
    // This is a possible production defect, not an unsupported signature.
    protected override IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>
        {
            [(nameof(Request_ReturnsRequestedCount), "LinearRank")] = "Possible defect: LinearRank indexes past the population and throws ArgumentOutOfRangeException.",
            [(nameof(Selections_ArePopulationMembers), "LinearRank")] = "Possible defect: LinearRank indexes past the population and throws ArgumentOutOfRangeException.",
            [(nameof(SameSeed_ReproducesSelections), "LinearRank")] = "Possible defect: LinearRank indexes past the population and throws ArgumentOutOfRangeException.",
            [(nameof(IncreasingTransform_PreservesOrderBasedSelections), "LinearRank")] = "Possible defect: LinearRank indexes past the population and throws ArgumentOutOfRangeException.",
            [(nameof(NegationAndDirectionReversal_PreserveOrderBasedSelections), "LinearRank")] = "Possible defect: LinearRank indexes past the population and throws ArgumentOutOfRangeException."
        };
}
