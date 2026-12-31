using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public sealed class PreselectingSelectorTests
{
    [Fact]
    public void Among_SelectsOnlyFromThePool()
    {
        var truncation = Scope().Resolve(new RandomSelector<RealVector>().Among(new BestSelector<RealVector>(), 0.5));

        var selected = truncation.Select(Members(5, 4, 3, 2, 1), 100, Rng()).Numbers();

        selected.Distinct().Order().ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void Among_CapsThePoolAtThePopulation()
    {
        var selector = Scope().Resolve(new RandomSelector<RealVector>().Among(new TournamentSelector<RealVector>(1), 100));

        selector.Select(Members(1, 2), 10, Rng()).Count.ShouldBe(10);
    }
}
