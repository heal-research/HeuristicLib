using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.SearchSpaces;

public class SearchSpaceCompatibilityTests
{
    /// <summary>
    /// Stands in for an operator that states no contract at all.
    /// </summary>
    private sealed record NothingDeclared : IOperator;

    /// <summary>
    /// Answers <see langword="true"/> for the named kinds, <see langword="false"/> for anything the search space
    /// states that is not among them, and <see langword="null"/> when <paramref name="opinionated"/> is false.
    /// </summary>
    private sealed record Declared(ValueArray<Type> Ensured, ValueArray<ICandidateInvariant<BoolVector>> Requires, bool opinionated = true) : IOperator, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) =>
            !opinionated ? null : Ensured.Contains(invariant.GetType());
    }

    [Fact]
    public void SpaceWithoutInvariants_AcceptsAnOperatorThatDeclaresNothing()
    {
        SearchSpaceCompatibility.IsCompatible(new NothingDeclared(), new NoInvariantSpace()).ShouldBeTrue();
    }

    /// <summary>
    /// Declaring is opt in. An operator that says nothing keeps whatever answer the type system already gave, so a
    /// search space can adopt invariants without invalidating operators written before them.
    /// </summary>
    [Fact]
    public void SpaceWithInvariants_DoesNotCheckAnOperatorThatDeclaresNothing()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(length: 4, cardinality: 2);

        SearchSpaceCompatibility.Check(new NothingDeclared(), space).ShouldBeEmpty();
        SearchSpaceCompatibility.Check(new Declared([], [], opinionated: false), space).ShouldBeEmpty();
    }

    /// <summary>
    /// A contract may depend on the operator's own configured values, so a guarantee that holds only over part of a
    /// parameter range can be stated honestly rather than dropped or overclaimed.
    /// </summary>
    [Fact]
    public void AContractMayDependOnTheOperatorsOwnParameters()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(length: 4, cardinality: 2);

        SearchSpaceCompatibility.IsCompatible(new ParameterDependent(Strength: 0.5), space).ShouldBeTrue();

        var incompatibility = SearchSpaceCompatibility.Check(new ParameterDependent(Strength: 3.0), space).ShouldHaveSingleItem();
        incompatibility.Reason.ShouldBe(IncompatibilityReason.OutputMayLeaveTheSearchSpace);
        incompatibility.InvariantName.ShouldBe("Cardinality(2)");
    }

    // An explanation is shown to the person who edits the configuration, so it avoids the metadata name Tagged`1.
    [Fact]
    public void AnExplanationNamesAGenericOperatorWithItsTypeArguments()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(length: 4, cardinality: 2);

        var incompatibility = SearchSpaceCompatibility.Check(new Tagged<int>(Tag: 1), space)[0];

        incompatibility.Explanation.ShouldStartWith($"Tagged<Int32> does not ensure {incompatibility.InvariantName}, which {nameof(FixedCardinalityBoolVectorSearchSpace)} requires");
    }

    // Stands in for a generic operator that ensures nothing the search space requires.
    private sealed record Tagged<TTag>(TTag Tag) : IOperator, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
        {
            return false;
        }
    }

    /// <summary>
    /// Stands in for an operator whose guarantee depends on how it is configured.
    /// </summary>
    /// <param name="Strength">
    /// Gets the perturbation strength. Larger values search more widely and are an ordinary choice; the range over
    /// which cardinality is still preserved is stated by <see cref="Ensures"/>.
    /// </param>
    private sealed record ParameterDependent(double Strength) : IOperator, IOperatorContract<BoolVector>
    {
        /// <summary>
        /// Cardinality survives only while <see cref="Strength"/> stays within <c>[0, 1]</c>. Length always survives.
        /// </summary>
        /// <remarks>
        /// This is the range in which the guarantee holds, not a recommendation. A strength above one remains a valid
        /// configuration; it simply stops keeping candidates inside a fixed cardinality search space, and validation
        /// reports that against the configuration rather than treating it as a defect.
        /// </remarks>
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant switch
        {
            BoolVectorLength => true,
            BoolVectorCardinality => Strength is >= 0.0 and <= 1.0,
            _ => null
        };
    }

    [Fact]
    public void PreservedKinds_AreMatchedByTypeNotByValue()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(length: 9, cardinality: 3);
        var declared = new Declared([typeof(BoolVectorLength), typeof(BoolVectorCardinality)], []);

        SearchSpaceCompatibility.IsCompatible(declared, space).ShouldBeTrue();
    }

    [Fact]
    public void RequiredInvariant_IsMetByAStrongerSpaceInvariant()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(length: 5, cardinality: 3);
        var declared = new Declared([typeof(BoolVectorLength), typeof(BoolVectorCardinality)], [new BoolVectorMinimumSetElements(2)]);

        SearchSpaceCompatibility.IsCompatible(declared, space).ShouldBeTrue();
    }

    [Fact]
    public void RequiredInvariant_IsNotMetByAWeakerSpaceInvariant()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(length: 5, cardinality: 1);
        var declared = new Declared([typeof(BoolVectorLength), typeof(BoolVectorCardinality)], [new BoolVectorMinimumSetElements(2)]);

        var incompatibility = SearchSpaceCompatibility.Check(declared, space).ShouldHaveSingleItem();

        incompatibility.Reason.ShouldBe(IncompatibilityReason.InputMayNotBeAccepted);
        incompatibility.InvariantName.ShouldBe("AtLeastSet(2)");
    }

    [Fact]
    public void CardinalityImpliesAMinimumItMeetsAndNothingStronger()
    {
        var exactlyThree = new BoolVectorCardinality(3);

        exactlyThree.Implies(new BoolVectorMinimumSetElements(2)).ShouldBeTrue();
        exactlyThree.Implies(new BoolVectorMinimumSetElements(3)).ShouldBeTrue();
        exactlyThree.Implies(new BoolVectorMinimumSetElements(4)).ShouldBeFalse();
        exactlyThree.Implies(new BoolVectorCardinality(3)).ShouldBeTrue();
        exactlyThree.Implies(new BoolVectorCardinality(2)).ShouldBeFalse();
        exactlyThree.Implies(new BoolVectorLength(3)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void MinimumCardinality_ImpliesOnlyAnEqualOrWeakerMinimum(int otherMinimum, bool expected)
    {
        var atLeastTwo = new BoolVectorMinimumSetElements(2);

        atLeastTwo.Implies(new BoolVectorMinimumSetElements(otherMinimum)).ShouldBe(expected);
    }

    [Fact]
    public void InvariantsDescribeTheCandidatesTheyName()
    {
        var twoOfFour = BoolVector.Create(true, false, true, false);

        new BoolVectorLength(4).Holds(twoOfFour).ShouldBeTrue();
        new BoolVectorLength(3).Holds(twoOfFour).ShouldBeFalse();
        new BoolVectorCardinality(2).Holds(twoOfFour).ShouldBeTrue();
        new BoolVectorMinimumSetElements(2).Holds(twoOfFour).ShouldBeTrue();
        new BoolVectorMinimumSetElements(3).Holds(twoOfFour).ShouldBeFalse();
    }

    /// <summary>
    /// A composition is only as strong as its weakest child: one child breaking an invariant decides the answer, and
    /// requirements accumulate across all of them.
    /// </summary>
    [Fact]
    public void ComposedContract_IsDecidedByTheWeakestChild()
    {
        var ensuresBoth = new Declared([typeof(BoolVectorLength), typeof(BoolVectorCardinality)], []);
        var ensuresLengthOnly = new Declared([typeof(BoolVectorLength)], [new BoolVectorMinimumSetElements(2)]);

        OperatorContractComposition.Ensures([ensuresBoth, ensuresLengthOnly], new BoolVectorLength(4)).ShouldBe(true);
        OperatorContractComposition.Ensures([ensuresBoth, ensuresLengthOnly], new BoolVectorCardinality(2)).ShouldBe(false);
        OperatorContractComposition.Requires<BoolVector>([ensuresBoth, ensuresLengthOnly]).ShouldBe([new BoolVectorMinimumSetElements(2)]);
    }

    /// <summary>
    /// A child with no opinion makes the composition undecided rather than incompatible, so a composition of operators
    /// that never opted in stays unchecked.
    /// </summary>
    [Fact]
    public void ComposedContract_IsUndecidedWhenAChildHasNoOpinion()
    {
        var silent = new Declared([], [], opinionated: false);
        var ensuresLength = new Declared([typeof(BoolVectorLength)], []);

        OperatorContractComposition.Ensures([silent, silent], new BoolVectorLength(4)).ShouldBeNull();
        OperatorContractComposition.Ensures([silent, ensuresLength], new BoolVectorLength(4)).ShouldBeNull();
        OperatorContractComposition.Ensures([ensuresLength, ensuresLength], new BoolVectorLength(4)).ShouldBe(true);
    }

    private sealed record NoInvariantSpace : SearchSpace<BoolVector>
    {
        public override bool Contains(BoolVector candidate) => true;
    }
}
