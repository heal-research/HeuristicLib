using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.RealVectors;

public class SelfAdaptiveEvolutionStrategyTests
{
    [Fact]
    public void SelfAdaptive_IsACommaStrategyOverCandidatesWithAStepSizePerPosition()
    {
        var algorithm = EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0);

        var strategy = algorithm.Algorithm.ShouldBeOfType<EvolutionStrategy<SelfAdaptiveCandidate<RealVector, RealVector>>>();
        strategy.Strategy.ShouldBe(EvolutionStrategyType.Comma);
        strategy.PopulationSize.ShouldBe(15);
        strategy.NumberOfChildren.ShouldBe(100);
        strategy.Mutator.ShouldBeOfType<LogNormalSelfAdaptiveMutator>();
        algorithm.Decoder.ShouldBe(StepSizeSelfAdaptation.ForVectors(stepSizePerPosition: true));
    }

    [Fact]
    public void SelfAdaptive_IsValidForARealVectorProblem_UnlessTheInitialStepSizeIsNotPositive()
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));

        EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0).Validate(problem).IsValid.ShouldBeTrue();
        EvolutionStrategy.SelfAdaptive(initialStepSize: 0.0).Validate(problem).IsValid.ShouldBeFalse();
    }
}
