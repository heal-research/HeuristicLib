using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes.RepresentationDesigns;

// Inherited bookkeeping, such as ALPS age, needs provenance: which members produced an offspring (spec § 5, #17). An
// algorithm can follow its selected parents back to their bookkeeping by reference if every selector returns elements
// of its input. This probe checks the library's selectors for that.
public sealed class BookkeepingProvenanceProbe(ITestOutputHelper output)
{
    [Fact]
    public void Selectors_ReturnElementsOfTheirInput()
    {
        var problem = new UnevaluatedProblem<int, AnyInteger>(new AnyInteger());
        EvaluatedCandidate<int>[] population = [.. Enumerable.Range(0, 10).Select(index => new EvaluatedCandidate<int>(index, new ObjectiveVector(index % 5)))];
        IOperator<Selection, int>[] selectors =
        [
            new BestSelector<int>(),
            new WorstSelector<int>(),
            new RandomSelector<int>(),
            new TournamentSelector<int>(2),
            new LinearRankSelector<int>(),
            new GeneralizedRankSelector<int>(1.5),
            new ProportionalSelector<int>(),
            new EliteSelector<int>(new RandomSelector<int>()),
            new OrderedParentPairsSelector<int>(new TournamentSelector<int>(2)),
            new DistinctParentPairsSelector<int>(new TournamentSelector<int>(2), 10),
            new GenderSpecificSelector<int>(new RandomSelector<int>(), new RandomSelector<int>()),
        ];

        var foreign = selectors.Where(selector =>
        {
            var executor = ResolutionScope.Create().Resolve<int, AnyInteger, IProblem<int, AnyInteger>>(selector, problem);
            var selected = executor.Select(population, 6, RandomNumberGenerator.Create(1));
            return !selected.All(member => population.Any(input => ReferenceEquals(input, member)));
        }).Select(selector => selector.GetType().Name).ToList();

        output.WriteLine(foreign.Count == 0 ? "every selector returns elements of its input" : $"new elements from: {string.Join(", ", foreign)}");
        foreign.ShouldBeEmpty();
    }
}

internal sealed record AnyInteger : SearchSpace<int>
{
    public override bool Contains(int candidate) => true;
}
