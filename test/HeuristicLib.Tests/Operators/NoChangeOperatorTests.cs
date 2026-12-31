using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators;

public sealed class NoChangeOperatorTests
{
    [Fact]
    public void TheInputIsReturnedUnchanged()
    {
        var parents = Vectors(3, 1, 2);
        var state = new PopulationState<RealVector> { Population = Population.From(Members(3, 1, 2)) };

        Scope().Resolve(NoChangeOperator<Mutation, RealVector>.Instance).Mutate(parents, Rng()).ShouldBe(parents);
        Scope().Resolve(NoChangeOperator<Refinement, RealVector>.Instance).Refine(parents, Rng()).ShouldBe(parents);
        Scope().Resolve(NoChangeOperator<Interception<PopulationState<RealVector>>, RealVector>.Instance).Transform(state, null, Rng()).ShouldBeSameAs(state);
    }
}
