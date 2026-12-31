using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class RoleConversionTests
{
    [Fact]
    public void ThereAndBack_ChangesNothing()
    {
        Mutate(new Noise().AsRefiner().AsMutator(), 1, 2, 3).ShouldBe(Mutate(new Noise(), 1, 2, 3));
        Refine(new Halve().AsMutator().AsRefiner(), 1, 2, 3).ShouldBe([0.5, 1, 1.5]);
    }

    [Fact]
    public void ACheckedAndRepeatedMutator_IsALocalSearch()
    {
        var localSearch = new Noise().AsRefiner().CheckedForImprovement().AsIterated(50);

        Math.Abs(Refine(localSearch, 5)[0]).ShouldBeLessThan(0.5);
    }

    [Fact]
    public void ACreator_ReplacesEveryParent()
    {
        Mutate(new Constant(7).AsMutator(), 1, 2, 3).ShouldBe([7, 7, 7]);
        Mutate(new Constant(7).AsMutator().AppliedAtRate(0), 1, 2, 3).ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void ACrossover_CrossesEachParentWithACreatedPartner()
    {
        // Digits returns 10 times the first parent plus the second.
        Mutate(new Digits().AsMutator(new Constant(7)), 1, 2, 3).ShouldBe([17, 27, 37]);
    }

    [Fact]
    public void ACrossover_GetsAnotherPartnerForEachParentAndCall()
    {
        var mutator = Scope().Resolve(new SelectSecondParentCrossover<RealVector>().AsMutator(new Uniform()));
        var random = Rng();

        double[] partners = [.. mutator.Mutate(Vectors(1, 2, 3), random.Fork(0)).Numbers(), .. mutator.Mutate(Vectors(1, 2, 3), random.Fork(1)).Numbers()];

        partners.Distinct().Count().ShouldBe(6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BestSelectorAsReplacer_MatchesTheLibraryReplacers(bool previousPopulationCompetes)
    {
        var previous = Members(1, 5, 3);
        var offspring = Members(2, 4, 0.5);
        var expected = previousPopulationCompetes
            ? Scope().Resolve(new PlusSelectionReplacer<RealVector>()).Replace(previous, offspring, 2, Rng())
            : Scope().Resolve(new CommaSelectionReplacer<RealVector>()).Replace(previous, offspring, 2, Rng());

        var actual = Scope().Resolve(new BestSelector<RealVector>().AsReplacer(previousPopulationCompetes)).Replace(previous, offspring, 2, Rng());

        actual.ShouldBe(expected);
        actual.Numbers().ShouldBe(previousPopulationCompetes ? [0.5, 1] : [0.5, 2]);
    }

    [Fact]
    public void ATournamentAsReplacer_CanKeepTheSameMemberTwice()
    {
        var replacer = Scope().Resolve(new TournamentSelector<RealVector>(3).AsReplacer(previousPopulationCompetes: true));

        var survivors = replacer.Replace(Members(1, 2, 3), Members(4, 5, 6), 20, Rng());

        survivors.Count.ShouldBe(20);
        survivors.Distinct().Count().ShouldBeLessThan(20);
    }

    [Fact]
    public void AnIslandModel_AcceptsASelectorAsItsReplacer()
    {
        var algorithm = IslandGeneticAlgorithm.Create(new Uniform(), new RandomParent(), new Noise(), numberOfIslands: 3, islandSize: 10, migrationInterval: 2, maximumGenerations: 5) with
        {
            ImmigrantReplacer = new TournamentSelector<RealVector>(2).AsReplacer(previousPopulationCompetes: true)
        };

        algorithm.CreateRun(Problem, Rng(), cancellationToken: TestContext.Current.CancellationToken).Complete()
            .Islands.Select(island => island.EvaluatedCandidates.Count).ShouldBe([10, 10, 10]);
    }
}
