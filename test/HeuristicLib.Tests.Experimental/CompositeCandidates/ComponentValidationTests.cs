using HEAL.HeuristicLib.RealVectors;
using InnerSpace = HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace>;
using OuterSpace = HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<
    HEAL.HeuristicLib.RealVectors.RealVector,
    HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace,
    HEAL.HeuristicLib.CompositeCandidates.CompositeCandidate<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.RealVector>,
    HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace>>;

namespace HEAL.HeuristicLib.Tests.Experimental.CompositeCandidates;

// Validation checks an operator on a component against that component's search space, however the component is reached.
public class ComponentValidationTests
{
    // The outer and the inner composite both have a first component, with different bounds. The inner composite is the
    // outer composite's second component.
    private static readonly OuterSpace SearchSpace = new(
        new BoundedRealVectorSearchSpace(1, 0, 1),
        new InnerSpace(new BoundedRealVectorSearchSpace(1, 0, 10), new BoundedRealVectorSearchSpace(1, 0, 10)));

    [Fact]
    public void Validation_ChecksTheCreatorOfANestedCompositeAgainstTheNestedSearchSpace()
    {
        var creator = CompositeCreator.Create(
            new ConstantVectorCreator(0.5).On(OuterSpace.Part1),
            CompositeCreator.Create(new ConstantVectorCreator(5).On(InnerSpace.Part1), new ConstantVectorCreator(5).On(InnerSpace.Part2)).On(OuterSpace.Part2));

        SearchConfigurationValidation.Validate(creator, SearchSpace).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validation_ReportsACreatorOutsideItsOwnComponentsBounds()
    {
        var creator = CompositeCreator.Create(
            new ConstantVectorCreator(5).On(OuterSpace.Part1),
            CompositeCreator.Create(new ConstantVectorCreator(5).On(InnerSpace.Part1), new ConstantVectorCreator(5).On(InnerSpace.Part2)).On(OuterSpace.Part2));

        var diagnostic = SearchConfigurationValidation.Validate(creator, SearchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Message.ShouldContain(nameof(ConstantVectorCreator));
        diagnostic.Message.ShouldContain("Bounds([0], [1])");
    }

    [Fact]
    public void Validation_ChecksAnOperatorOnAComponentOfAComponentAgainstThatComponentsSearchSpace()
    {
        var mutator = new Shifting().On(OuterSpace.Part2.Then(InnerSpace.Part1)).KeepOthers();

        var diagnostic = SearchConfigurationValidation.Validate(mutator, SearchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("Slots[0].Operator");
        diagnostic.Message.ShouldContain("Bounds([0], [10])");
    }

    // Promises nothing about the bounds of what it returns.
    private sealed record Shifting : SingleCandidateMutator<RealVector>, IOperatorContract<RealVector>
    {
        public bool? Ensures(ICandidateInvariant<RealVector> invariant)
        {
            return invariant is RealVectorBounds ? false : null;
        }

        public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random) => parent + 1;
    }
}
