using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.Composite;

// Validation checks an operator on a component against that component's search space, however the component is reached.
public class ComponentValidationTests
{
    private static readonly ComponentKey<RealVector, BoundedRealVectorSearchSpace> Speed = new("Speed");
    private static readonly ComponentKey<KeyedComposite, KeyedCompositeSpace> Inner = new("Inner");

    // The outer and the inner composite both have a component named Speed, with different bounds.
    private static readonly KeyedCompositeSpace InnerSpace = KeyedCompositeSpace.Empty.With(Speed, new BoundedRealVectorSearchSpace(1, 0, 10));
    private static readonly KeyedCompositeSpace SearchSpace = KeyedCompositeSpace.Empty.With(Speed, new BoundedRealVectorSearchSpace(1, 0, 1)).With(Inner, InnerSpace);

    [Fact]
    public void Validation_ChecksTheCreatorOfANestedCompositeAgainstTheNestedSearchSpace()
    {
        var creator = ComponentwiseCreator.Create(
            new ConstantVectorCreator(0.5).On(Speed),
            ComponentwiseCreator.Create(new ConstantVectorCreator(5).On(Speed)).On(Inner));

        SearchConfigurationValidation.Validate(creator, SearchSpace).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validation_ReportsACreatorOutsideItsOwnComponentsBounds()
    {
        var creator = ComponentwiseCreator.Create(
            new ConstantVectorCreator(5).On(Speed),
            ComponentwiseCreator.Create(new ConstantVectorCreator(5).On(Speed)).On(Inner));

        var diagnostic = SearchConfigurationValidation.Validate(creator, SearchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Message.ShouldContain(nameof(ConstantVectorCreator));
        diagnostic.Message.ShouldContain("Bounds([0], [1])");
    }

    [Fact]
    public void Validation_ChecksAnOperatorOnAComponentOfAComponentAgainstThatComponentsSearchSpace()
    {
        var mutator = new Shifting().On(Inner.Then(Speed));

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
