using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.SearchSpaces;
using InnerSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;
using OuterSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<
    HEAL.HeuristicLib.Encodings.RealVectors.RealVector,
    HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace,
    HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>,
    HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>>;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.Composite;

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
            OuterSpace.Part1.CreatedBy(new ConstantVectorCreator(0.5)),
            OuterSpace.Part2.CreatedBy(CompositeCreator.Create(InnerSpace.Part1.CreatedBy(new ConstantVectorCreator(5)), InnerSpace.Part2.CreatedBy(new ConstantVectorCreator(5)))));

        SearchConfigurationValidation.Validate(creator, SearchSpace).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validation_ReportsACreatorOutsideItsOwnComponentsBounds()
    {
        var creator = CompositeCreator.Create(
            OuterSpace.Part1.CreatedBy(new ConstantVectorCreator(5)),
            OuterSpace.Part2.CreatedBy(CompositeCreator.Create(InnerSpace.Part1.CreatedBy(new ConstantVectorCreator(5)), InnerSpace.Part2.CreatedBy(new ConstantVectorCreator(5)))));

        var diagnostic = SearchConfigurationValidation.Validate(creator, SearchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Message.ShouldContain(nameof(ConstantVectorCreator));
        diagnostic.Message.ShouldContain("Bounds([0], [1])");
    }

    [Fact]
    public void Validation_ChecksAnOperatorOnAComponentOfAComponentAgainstThatComponentsSearchSpace()
    {
        var mutator = new Shifting().On(OuterSpace.Part2.Then(InnerSpace.Part1));

        var diagnostic = SearchConfigurationValidation.Validate(mutator, SearchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldEndWith(nameof(ComponentMutator<,,,>.Mutator));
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
