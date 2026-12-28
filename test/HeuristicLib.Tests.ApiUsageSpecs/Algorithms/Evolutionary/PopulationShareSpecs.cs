using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Evolutionary;

// A size of an evolutionary algorithm is an integer count or a fraction of the population.
public class PopulationShareSpecs
{
    [Fact]
    public void AGeneticAlgorithmTakesElitesAndTournamentsAsCountsOrShares()
    {
        var problem = new TravelingSalesmanProblem();

        var counts = GeneticAlgorithm.For(problem, selector: TournamentSelector.For(problem, tournamentSize: 4), populationSize: 100, elites: 5);
        var shares = GeneticAlgorithm.For(problem, selector: TournamentSelector.For(problem, tournamentSize: 0.04), populationSize: 100, elites: 0.05);
        var larger = shares with { PopulationSize = 200 };

        counts.Elites.Count.ShouldBe(5);
        shares.Elites.Fraction.ShouldBe(0.05);
        shares.Elites.ToCount(shares.PopulationSize).ShouldBe(5);
        larger.Elites.ToCount(larger.PopulationSize).ShouldBe(10);
    }

    [Fact]
    public void AGeneticAlgorithmFillsThePlacesItsElitesLeaveOrTakesANumberOfOffspring()
    {
        var problem = new TravelingSalesmanProblem();

        var filling = GeneticAlgorithm.For(problem, populationSize: 100, elites: 5);
        var wholeGenerations = GeneticAlgorithm.For(problem, populationSize: 100, elites: 5, numberOfOffspring: 1.0);

        filling.NumberOfOffspring.ShouldBeNull();
        wholeGenerations.NumberOfOffspring?.ToCount(wholeGenerations.PopulationSize).ShouldBe(100);
    }

    [Fact]
    public void AnEvolutionStrategyTakesItsOffspringAsACountOrARatio()
    {
        var problem = new TravelingSalesmanProblem();

        var count = EvolutionStrategy.For(problem, populationSize: 15, numberOfOffspring: 105);
        var ratio = EvolutionStrategy.For(problem, populationSize: 15, numberOfOffspring: 7.0);

        count.NumberOfOffspring.Count.ShouldBe(105);
        ratio.NumberOfOffspring.ToCount(ratio.PopulationSize).ShouldBe(105);
    }

    [Fact]
    public void SelectorsAndReplacersTakeAShareOfTheirRequest()
    {
        var problem = new TravelingSalesmanProblem();

        var selector = TournamentSelector.For(problem, tournamentSize: 3).CombinedWithElites(0.05);
        var replacer = ElitismReplacer.For(problem, elites: 0.05);
        var crowding = ParetoCrowdingTournamentSelector.For(problem, dominateOnEqualities: true, tournamentSize: 0.1);

        selector.Elites.Fraction.ShouldBe(0.05);
        replacer.Elites.Fraction.ShouldBe(0.05);
        crowding.TournamentSize.Fraction.ShouldBe(0.1);
    }
}
