using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Representations;
using LibrarySpace = HEAL.HeuristicLib.BoolVectors.FixedCardinalityBoolVectorSearchSpace;

// The page explains the library's own declarations, so these types repeat them under the same names.
namespace HEAL.HeuristicLib.Tests.Docs.Extending.Invariants;

#region invariant-declaration
public sealed record BoolVectorCardinality(int Cardinality) : ICandidateInvariant<BoolVector>
{
    public string Name => $"Cardinality({Cardinality})";

    public bool Holds(BoolVector candidate)
    {
        return candidate.TrueCount() == Cardinality;
    }
    #endregion invariant-declaration

    #region invariant-implies
    public bool Implies(ICandidateInvariant<BoolVector> other)
    {
        return other switch
        {
            BoolVectorCardinality cardinality => cardinality.Cardinality == Cardinality,
            BoolVectorMinimumSetElements minimum => Cardinality >= minimum.Minimum,
            _ => false
        };
    }
    #endregion invariant-implies
    #region invariant-declaration
}
#endregion invariant-declaration

public sealed record FixedCardinalityBoolVectorSearchSpace(int Length, int Cardinality) : SearchSpace<BoolVector>
{
    #region search-space-invariants
    public override ValueArray<ICandidateInvariant<BoolVector>> Invariants =>
        [new BoolVectorLength(Length), new BoolVectorCardinality(Cardinality)];
    #endregion search-space-invariants

    public override bool Contains(BoolVector candidate) => candidate.Count == Length && candidate.TrueCount() == Cardinality;
}

#region operator-contract
public sealed record BitSwapMutator
    : SingleCandidateMutator<BoolVector, FixedCardinalityBoolVectorSearchSpace>, IOperatorContract<BoolVector>
{
    public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
    {
        return invariant switch
        {
            BoolVectorLength or BoolVectorCardinality => true,
            _ => null
        };
    }
    #endregion operator-contract

    public override BoolVector MutateCandidate(
        BoolVector parent,
        IRandomNumberGenerator random,
        FixedCardinalityBoolVectorSearchSpace searchSpace)
    {
        return HEAL.HeuristicLib.BoolVectors.BitSwapMutator.Mutate(parent, random, searchSpace.Cardinality);
    }
    #region operator-contract
}
#endregion operator-contract

public sealed record ClearSecondSetElementMutator : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
{
    #region operator-requires
    public ValueArray<ICandidateInvariant<BoolVector>> Requires => [new BoolVectorMinimumSetElements(2)];
    #endregion operator-requires

    public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorLength ? true : null;

    public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random)
    {
        var second = parent.Index().Where(element => element.Item).ElementAt(1).Index;
        return new BoolVector(parent.Select((value, index) => value && index != second));
    }
}

#region operator-restores
public sealed record CardinalityRepair
    : SingleCandidateRefiner<BoolVector, FixedCardinalityBoolVectorSearchSpace>, IOperatorContract<BoolVector>
{
    public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
    {
        return invariant is BoolVectorLength or BoolVectorCardinality ? true : null;
    }

    public bool Restores(ICandidateInvariant<BoolVector> invariant)
    {
        return invariant is BoolVectorCardinality;
    }

    public override BoolVector RefineCandidate(
        BoolVector candidate,
        IRandomNumberGenerator random,
        FixedCardinalityBoolVectorSearchSpace searchSpace)
    {
        // Keeps the first set elements and fills up from the front.
        var elements = candidate.ToArray();
        var missing = searchSpace.Cardinality - elements.Count(element => element);
        for (var i = 0; i < elements.Length && missing > 0; i++)
        {
            if (!elements[i])
            {
                elements[i] = true;
                missing--;
            }
        }

        for (var i = elements.Length - 1; i >= 0 && missing < 0; i--)
        {
            if (elements[i])
            {
                elements[i] = false;
                missing++;
            }
        }

        return new BoolVector(elements);
    }
}
#endregion operator-restores

public sealed class InvariantDocumentationSpecs
{
    [Fact]
    public void ARepairMakesUpForTheStepBeforeIt()
    {
        var searchSpace = new FixedCardinalityBoolVectorSearchSpace(Length: 4, Cardinality: 2);
        var repair = new CardinalityRepair();
        var random = RandomNumberGenerator.Create(seed: 1);
        BoolVector[] samples = [new(true, true, false, false), new(true, true, true, true), new(false, false, false, false)];

        OperatorContractVerification.Verify(repair, searchSpace, samples, candidate => repair.RefineCandidate(candidate, random, searchSpace)).ShouldBeEmpty();
        // Only a sample outside the search space shows that a repair does nothing.
        OperatorContractVerification.Verify(repair, searchSpace, samples, candidate => candidate).ShouldNotBeEmpty();
        OperatorContractVerification.Verify(repair, searchSpace, samples[..1], candidate => candidate).ShouldBeEmpty();

        SearchConfigurationValidation.Validate(new FlipFirstElement(), searchSpace).IsValid.ShouldBeFalse();
        SearchConfigurationValidation.Validate(new FlipFirstElement().TransformWith(repair), searchSpace).IsValid.ShouldBeTrue();
    }

    private sealed record FlipFirstElement : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorLength;

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random)
        {
            return new BoolVector(parent.Select((value, index) => index == 0 ? !value : value));
        }
    }

    [Fact]
    public void AnExactCardinalityImpliesASmallerMinimum()
    {
        var cardinality = new BoolVectorCardinality(5);

        cardinality.Implies(new BoolVectorMinimumSetElements(2)).ShouldBeTrue();
        cardinality.Implies(new BoolVectorMinimumSetElements(6)).ShouldBeFalse();
        // The library declares the same.
        new HEAL.HeuristicLib.BoolVectors.BoolVectorCardinality(5).Implies(new BoolVectorMinimumSetElements(2)).ShouldBeTrue();
        cardinality.Name.ShouldBe(new HEAL.HeuristicLib.BoolVectors.BoolVectorCardinality(5).Name);
        new FixedCardinalityBoolVectorSearchSpace(8, 5).Invariants.Select(invariant => invariant.Name)
            .ShouldBe(new LibrarySpace(8, 5).Invariants.Select(invariant => invariant.Name));
    }

    [Fact]
    public void TheShownContractIsTheOneOfTheLibrary()
    {
        IOperatorContract<BoolVector> shown = new BitSwapMutator();
        IOperatorContract<BoolVector> library = new HEAL.HeuristicLib.BoolVectors.BitSwapMutator();

        // Each mutator answers for the cardinality type it is written against.
        shown.Ensures(new BoolVectorCardinality(5)).ShouldBe(true);
        library.Ensures(new HEAL.HeuristicLib.BoolVectors.BoolVectorCardinality(5)).ShouldBe(true);
        shown.Ensures(new BoolVectorLength(8)).ShouldBe(true);
        library.Ensures(new BoolVectorLength(8)).ShouldBe(true);
        shown.Ensures(new BoolVectorMinimumSetElements(2)).ShouldBeNull();
        library.Ensures(new BoolVectorMinimumSetElements(2)).ShouldBeNull();
        shown.Requires.ShouldBe(library.Requires);
    }

    [Fact]
    public void ADeclaredContractIsVerifiedAgainstSamples()
    {
        var mutator = new BitSwapMutator();
        var random = RandomNumberGenerator.Create(seed: 1);
        var constrained = new FixedCardinalityBoolVectorSearchSpace(Length: 4, Cardinality: 2);
        BoolVector[] samples = [new(true, true, false, false), new(false, true, false, true)];

        #region verify-contract
        var violations = OperatorContractVerification.Verify(
            mutator,
            constrained,
            samples,
            candidate => mutator.MutateCandidate(candidate, random, constrained));

        violations.ShouldBeEmpty();
        #endregion verify-contract

        // A mutator that breaks its promise is reported.
        OperatorContractVerification.Verify(mutator, constrained, samples, _ => new BoolVector(true, false, false, false)).ShouldNotBeEmpty();
    }

    [Fact]
    public void AMinimumIsRequiredOfTheInput()
    {
        new ClearSecondSetElementMutator().Requires.ShouldBe([new BoolVectorMinimumSetElements(2)]);
        new ClearSecondSetElementMutator()
            .MutateCandidate(new BoolVector(true, false, true), RandomNumberGenerator.Create(seed: 1))
            .ShouldBe(new BoolVector(true, false, false));
    }
}
