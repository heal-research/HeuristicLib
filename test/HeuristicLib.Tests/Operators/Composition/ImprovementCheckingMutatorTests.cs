using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class ImprovementCheckingMutatorTests
{
    [Fact]
    public void ACheckedMutator_NeverGetsWorse()
    {
        Mutate(new Add(1).CheckedForImprovement(), -3, 0, 3).ShouldBe([-2, 0, 3]);
        Mutate(new Add(1).CheckedForImprovement(criterion: ImprovementChecking.MinimumImprovement(-100)), -3, 0, 3).ShouldBe([-2, 1, 4]);
    }
}
