using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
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
        diagnostic.Path.ShouldBe(nameof(Deriving.Child));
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

        report.Diagnostics.ShouldHaveSingleItem().Path.ShouldBe($"{nameof(Deriving.Child)}.{nameof(Passing.Child)}");
    }

    // The search space is not the one the owner derives from, so the derivation returns null.
    [Fact]
    public void Validation_ChecksOnlySettingsBelowADerivationThatReturnsNull()
    {
        SearchConfigurationValidation.Validate(new Passing(new LengthChanging()), Derived).IsValid.ShouldBeFalse();
        SearchConfigurationValidation.Validate(new Deriving(new LengthChanging()), Derived).IsValid.ShouldBeTrue();

        var seen = new List<(IProblem?, ISearchSpace?)>();
        var report = SearchConfigurationValidation.Validate(new Deriving(new Passing(new Checked(Size: -1) { Seen = seen })), Derived);

        report.Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Child.Child.Size");
        seen.ShouldBe([(null, null)]);
    }

    // The owner creates the child's problem during the run, so the run's problem is not the child's.
    [Fact]
    public void Validation_ChecksSettingsBelowADerivationAgainstTheDerivedSearchSpaceWithoutAProblem()
    {
        var seen = new List<(IProblem?, ISearchSpace?)>();
        var problem = FuncProblem.Create(static (int x) => x, new RunSpace(), SingleObjective.Minimize);

        SearchConfigurationValidation.Validate(new Deriving(new Passing(new Checked(Size: 4) { Seen = seen })), problem, ExecutionSignature.For<RunSpace, FuncProblem<int, RunSpace>, ISearchState>())
            .IsValid.ShouldBeTrue();

        seen.ShouldBe([(null, Derived)]);
    }

    // A size of -1 is wrong wherever the configuration runs, so it is reported once. Whether a size fits depends on the
    // search space, so it is checked under each owner.
    [Theory]
    [InlineData(-1, new[] { "First.Size: must not be negative, but is -1" })]
    [InlineData(5, new[] { "First.Size: must be at most 4, but is 5" })]
    [InlineData(6, new[] { "First.Size: must be at most 4, but is 6", "Second.Size: must be at most 5, but is 6" })]
    public void Validation_ReportsASettingOfASharedChildOncePerDifferentFinding(int size, string[] expected)
    {
        var shared = new Checked(size);

        var report = SearchConfigurationValidation.Validate(new Splitting(shared, shared), new RunSpace());

        report.Diagnostics.Select(diagnostic => diagnostic.ToString()).ShouldBe(expected);
    }

    // The owner whose derivation returns null is reached first, but nothing is known about the child there.
    [Fact]
    public void Validation_ChecksASharedChildOnlyWhereItsSearchSpaceIsKnown()
    {
        var seen = new List<(IProblem?, ISearchSpace?)>();
        var shared = new Checked(Size: 4) { Seen = seen };
        var onlyFromRunSpace = new Deriving(shared);

        SearchConfigurationValidation.Validate(new Splitting(onlyFromRunSpace, shared), new RunSpace()).IsValid.ShouldBeTrue();

        seen.ShouldBe([(null, new BoolVectorSearchSpace(Length: 5))]);
    }

    // Both report the same invariant, but against different search spaces, so the child's does not stand in for the owner's.
    [Fact]
    public void Validation_ReportsAnOwnerFailingTheInvariantItsDerivingChildAlsoFails()
    {
        var owner = new DerivingMutator(new LengthChanging());

        var report = SearchConfigurationValidation.Validate(owner, Derived);

        report.Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(
            [nameof(DerivingMutator.Child), ""],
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

        report.Diagnostics.ShouldHaveSingleItem().Path.ShouldBe(failingSlot);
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

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => BoolVector.Create(parent.Append(true));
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

    // Needs a size that fits the search space, and records what it is checked against.
    private sealed record Checked(int Size) : IConfigurationNode
    {
        public List<(IProblem?, ISearchSpace?)> Seen { get; init; } = [];

        public static Parameter<Checked, int> SizeParameter { get; } =
            new(nameof(Size), static node => node.Size, static (node, value) => node with { Size = value });

        public IReadOnlyList<IParameter> GetParameters() => [SizeParameter];

        public void Validate(ValidationContext context)
        {
            Seen.Add((context.Problem, context.SearchSpace));
            context.Require(Size >= 0, SizeParameter, "must not be negative");
            if (context.SearchSpace is BoolVectorSearchSpace searchSpace)
                context.Require(Size <= searchSpace.Length, SizeParameter, $"must be at most {searchSpace.Length}");
        }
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
