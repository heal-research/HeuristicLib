using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Execution;

// Which search space validation checks a child against, when its owner derives the one the child runs over.
public class ChildSearchSpaceTests
{
    private static readonly BoolVectorSearchSpace Derived = new(Length: 4);

    [Fact]
    public void ChildSearchSpace_IsTheOwnersUnlessTheParameterDerivesAnother()
    {
        var run = TypedSearchSpace.Of(new RunSpace());

        ((IParameter)Passing.ChildParameter).ChildSearchSpace(new Passing(new LengthChanging()), run).ShouldBeSameAs(run);
        ((IParameter)Deriving.ChildParameter).ChildSearchSpace(new Deriving(new LengthChanging()), run)!.SearchSpace.ShouldBe(Derived);
    }

    [Fact]
    public void Validation_ChecksAChildAgainstTheSearchSpaceItsParameterDerives()
    {
        var report = SearchConfigurationValidation.Validate(new Deriving(new LengthChanging()), new RunSpace());

        var diagnostic = report.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe($"{nameof(Deriving)}.{nameof(Deriving.Child)}");
        diagnostic.Message.ShouldContain(nameof(LengthChanging));
        diagnostic.Message.ShouldContain(nameof(BoolVectorSearchSpace));
    }

    // Without the derivation, the child is an operator over another candidate type than the search space, which is not checked.
    [Fact]
    public void Validation_DoesNotCheckAChildOverAnotherCandidateTypeWithoutADerivation()
    {
        SearchConfigurationValidation.Validate(new Passing(new LengthChanging()), new RunSpace()).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validation_ChecksEverythingBelowADerivationAgainstTheDerivedSearchSpace()
    {
        var report = SearchConfigurationValidation.Validate(new Deriving(new Passing(new LengthChanging())), new RunSpace());

        report.Diagnostics.ShouldHaveSingleItem().Path.ShouldEndWith($"{nameof(Deriving.Child)}.{nameof(Passing.Child)}");
    }

    // The search space is not the one the owner derives from, so the derivation returns null.
    [Fact]
    public void Validation_DoesNotCheckBelowADerivationThatReturnsNull()
    {
        SearchConfigurationValidation.Validate(new Passing(new LengthChanging()), Derived).IsValid.ShouldBeFalse();
        SearchConfigurationValidation.Validate(new Deriving(new LengthChanging()), Derived).IsValid.ShouldBeTrue();
    }

    // Both report the same invariant, but against different search spaces, so the child's does not stand in for the owner's.
    [Fact]
    public void Validation_ReportsAnOwnerFailingTheInvariantItsDerivingChildAlsoFails()
    {
        var owner = new DerivingMutator(new LengthChanging());

        var report = SearchConfigurationValidation.Validate(owner, Derived);

        report.Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(
            [$"{nameof(DerivingMutator)}.{nameof(DerivingMutator.Child)}", nameof(DerivingMutator)],
            ignoreOrder: true);
    }

    // One mutator instance under two owners that derive different search spaces is checked against each of them,
    // whichever is reached first.
    [Theory]
    [InlineData(4, nameof(Splitting.Second))]
    [InlineData(5, nameof(Splitting.First))]
    public void Validation_ChecksASharedChildAgainstEverySearchSpaceItIsReachedUnder(int keptLength, string failingSlot)
    {
        var shared = new KeepsLength(keptLength);

        var report = SearchConfigurationValidation.Validate(new Splitting(shared, shared), new RunSpace());

        report.Diagnostics.ShouldHaveSingleItem().Path.ShouldBe($"{nameof(Splitting)}.{failingSlot}");
    }

    private sealed class RunSpace : ISearchSpace<int>
    {
        public bool Contains(int candidate) => true;
    }

    // Promises nothing about the length of what it returns.
    private sealed record LengthChanging : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
        {
            return invariant is BoolVectorLength ? false : null;
        }

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => BoolVector.Create([.. parent, true]);
    }

    // Keeps the length of vectors of one length only.
    private sealed record KeepsLength(int Length) : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
        {
            return invariant is BoolVectorLength length ? length.Length == Length : null;
        }

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => parent;
    }

    // Runs its first child over vectors of length 4 and its second over vectors of length 5.
    private sealed record Splitting(IConfigurationNode First, IConfigurationNode Second) : IConfigurationNode
    {
        public static Parameter<Splitting, IConfigurationNode> FirstParameter { get; } =
            new(nameof(First), static splitting => splitting.First, static (splitting, value) => splitting with { First = value })
            {
                ChildSearchSpace = static (_, _) => TypedSearchSpace.Of(new BoolVectorSearchSpace(Length: 4))
            };

        public static Parameter<Splitting, IConfigurationNode> SecondParameter { get; } =
            new(nameof(Second), static splitting => splitting.Second, static (splitting, value) => splitting with { Second = value })
            {
                ChildSearchSpace = static (_, _) => TypedSearchSpace.Of(new BoolVectorSearchSpace(Length: 5))
            };

        public IReadOnlyList<IParameter> GetParameters() => [FirstParameter, SecondParameter];
    }

    private sealed record DerivingMutator(IOperator<Mutation, BoolVector> Child) : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
    {
        public static Parameter<DerivingMutator, IOperator<Mutation, BoolVector>> ChildParameter { get; } =
            new(nameof(Child), static mutator => mutator.Child, static (mutator, value) => mutator with { Child = value })
            {
                ChildSearchSpace = static (_, _) => TypedSearchSpace.Of(Derived)
            };

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), ChildParameter];

        public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
        {
            return invariant is BoolVectorLength ? false : null;
        }

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => parent;
    }

    private sealed record Passing(IConfigurationNode Child) : IConfigurationNode
    {
        public static Parameter<Passing, IConfigurationNode> ChildParameter { get; } =
            new(nameof(Child), static passing => passing.Child, static (passing, value) => passing with { Child = value });

        public IReadOnlyList<IParameter> GetParameters() => [ChildParameter];
    }

    private sealed record Deriving(IConfigurationNode Child) : IConfigurationNode
    {
        public static Parameter<Deriving, IConfigurationNode> ChildParameter { get; } =
            new(nameof(Child), static deriving => deriving.Child, static (deriving, value) => deriving with { Child = value })
            {
                ChildSearchSpace = static (_, searchSpace) => searchSpace is RunSpace ? TypedSearchSpace.Of(Derived) : null
            };

        public IReadOnlyList<IParameter> GetParameters() => [ChildParameter];
    }
}
