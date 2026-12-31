using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Tests.Representations;

public sealed class RepairValidationTests
{
    [Fact]
    public void AnUnsuitableOperator_IsFoundBehindEveryConversion()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(6, 3);
        var flip = new BitFlipMutator();
        var direct = SearchConfigurationValidation.Validate(flip, space);
        direct.IsValid.ShouldBeFalse();

        SearchConfigurationValidation.Validate(flip.AsRefiner(), space).Diagnostics.Single().Location.ToString().ShouldBe("Mutator");
        SearchConfigurationValidation.Validate(flip.AsRefiner().AsMutator(), space).Diagnostics.Single().Location.ToString().ShouldBe("Refiner.Mutator");
        SearchConfigurationValidation.Validate(new BitUniformCrossover().AsMutator(new RandomBoolVectorCreator()), space).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void ARepairAfterAnUnsuitableOperator_IsAccepted()
    {
        var flip = new BitFlipMutator();
        var swap = new BitSwapMutator();
        var repair = new RestoreCardinality();
        var asMutator = repair.AsMutator();

        Check(flip.TransformWith(repair)).ShouldBe("");
        Check(flip.Then(asMutator)).ShouldBe("");
        Check(flip.Then(swap, asMutator)).ShouldBe("");
        Check(flip.TransformWith(repair).AsIterated(3)).ShouldBe("");
        Check(flip.AppliedAtRate(0.5).TransformWith(repair)).ShouldBe("");
        Check(new BitUniformCrossover().TransformWith(repair)).ShouldBe("");
        Check(new BitUniformCrossover().AsMutator(new RandomFixed()).TransformWith(repair)).ShouldBe("");

        // A repair of the candidates outside the search space repairs all that need it.
        Check(flip.TransformWith(repair.AppliedIf(new OutsideSearchSpaceCondition<BoolVector>()))).ShouldBe("");
        Check(flip.TransformWith(repair.AppliedIf(new InSearchSpaceCondition<BoolVector>()))).ShouldBe("ChildOperator");

        // A swap only keeps the number of set bits, so it repairs nothing.
        Check(flip.Then(swap)).ShouldBe("ChildOperators[0]");
        Check(flip.TransformWith(swap.AsRefiner())).ShouldBe("ChildOperator");
        // The repair comes too early, does not always run, or never runs.
        Check(asMutator.Then(flip)).ShouldBe("ChildOperators[1]");
        Check(flip.Then(asMutator.AppliedAtRate(0.5))).ShouldBe("ChildOperators[0]");
        Check(flip.Then(asMutator.AsIterated(0))).ShouldBe("ChildOperators[0]");
        // The same instance is fine in one place and not in another.
        Check(flip.Then(asMutator, flip)).ShouldBe("ChildOperators[2]");
        // A stage gets what the stages before it leave, not a member of the search space.
        Check(flip.Then(new NeedsTwo(), asMutator)).ShouldBe("ChildOperators[1]");
        Check(flip.Then(asMutator, new NeedsTwo())).ShouldBe("");
        // An algorithm does not say in which order its slots run.
        Check(GeneticAlgorithm.Create(new RandomFixed(), new BitUniformCrossover(), swap, refiner: repair)).ShouldBe("Crossover");
    }

    [Fact]
    public void ANestedSequence_IsCheckedLikeAFlatOne()
    {
        var flip = new BitFlipMutator();
        var repair = new RestoreCardinality();
        var asMutator = repair.AsMutator();
        var needs = new NeedsTwo();

        Check(flip.Then(asMutator.Then(needs))).ShouldBe("");
        Check(flip.TransformWith(repair.Then(needs.AsRefiner()))).ShouldBe("");
        Check(new BitUniformCrossover().TransformWith(repair.Then(needs.AsRefiner()))).ShouldBe("");
        Check(flip.Then(needs.Then(asMutator))).ShouldBe("ChildOperators[1].ChildOperators[0]");
    }

    [Fact]
    public void ARepeatedOperator_IsAlsoCheckedOnItsOwnResult()
    {
        var repair = new RestoreCardinality();
        var asMutator = repair.AsMutator();
        var unstable = new NeedsTwoAndBreaks();

        Check(unstable.AsIterated(1).TransformWith(repair)).ShouldBe("");
        Check(unstable.AsIterated(2).TransformWith(repair)).ShouldBe("ChildOperator.ChildOperator");
        Check(new NeedsTwo().Then(new BitFlipMutator()).AsIterated(3).TransformWith(repair)).ShouldBe("ChildOperator.ChildOperator.ChildOperators[0]");
        Check(unstable.Then(asMutator).AsIterated(3)).ShouldBe("");
        // One finding, although the operator is checked twice.
        Check(new BitFlipMutator().AsIterated(2)).ShouldBe("ChildOperator");
        // The same instance in two places is checked once at each of them.
        Check(unstable.Then(unstable, asMutator)).ShouldBe("ChildOperators[1]");
        Check(new TwoSteps(unstable, unstable).TransformWith(repair)).ShouldBe("ChildOperator.Second");
        Check(new TwoSteps(new BitFlipMutator(), asMutator)).ShouldBe("");
    }

    [Fact]
    public void AnImprovementCheck_AnswersForItsChild()
    {
        var flip = new BitFlipMutator();
        var asMutator = new RestoreCardinality().AsMutator();

        Check(flip.CheckedForImprovement().Then(new NeedsTwo(), asMutator)).ShouldBe("ChildOperators[1]");
        Check(flip.AsRefiner().CheckedForImprovement().Then(new NeedsTwo().AsRefiner(), new RestoreCardinality())).ShouldBe("ChildOperators[1].Mutator");
        // It can keep the broken candidate, so it repairs nothing.
        Check(flip.Then(asMutator.CheckedForImprovement())).ShouldBe("ChildOperators[0]");
    }

    [Fact]
    public void ANewCandidate_ReplacesABrokenOne()
    {
        var flip = new BitFlipMutator();
        var replace = new RandomFixed().AsMutator();

        Check(flip.Then(replace, new NeedsTwo())).ShouldBe("");
        Check(flip.Then(new BitUniformCrossover().TransformWith(new RestoreCardinality()).AsMutator(new RandomFixed()))).ShouldBe("");
        Check(flip.Then(replace.AppliedIf(new OutsideSearchSpaceCondition<BoolVector>()))).ShouldBe("");
        Check(flip.Then(replace.AppliedAtRate(0.5))).ShouldBe("ChildOperators[0]");
        Check(flip.Then(new RandomBoolVectorCreator().AsMutator())).ShouldNotBe("");
    }

    [Fact]
    public void AConditionalOperator_AnswersForBothOfItsOperators()
    {
        var flip = new BitFlipMutator();
        var swap = new BitSwapMutator();
        var asMutator = new RestoreCardinality().AsMutator();
        var outside = new OutsideSearchSpaceCondition<BoolVector>();

        Check(flip.Then(asMutator.AppliedIf(outside, otherwise: swap))).ShouldBe("");
        Check(flip.Then(asMutator.AppliedIf(outside, otherwise: flip))).ShouldBe("ChildOperators[0],ChildOperators[1].Otherwise");
        Check(swap.AppliedIf(outside, otherwise: flip)).ShouldBe("Otherwise");
        // Two repairs restore the invariant whatever the condition says.
        Check(flip.Then(asMutator.AppliedIf(new InSearchSpaceCondition<BoolVector>(), otherwise: asMutator))).ShouldBe("");
        // Validation does not use that the other operator gets only candidates in the search space here.
        Check(flip.Then(asMutator.AppliedIf(outside, otherwise: new NeedsTwo()))).ShouldBe("ChildOperators[1].Otherwise");
        Check(flip.AppliedIf(outside)).ShouldBe("ChildOperator");
    }

    [Fact]
    public void AnOperatorThatChangesNothing_KeepsEveryInvariant()
    {
        IOperatorContract<BoolVector>[] unchanged =
        [
            NoChangeOperator<Mutation, BoolVector>.Instance, NoChangeOperator<Refinement, BoolVector>.Instance, SelectFirstParentCrossover<BoolVector>.Instance,
            SelectSecondParentCrossover<BoolVector>.Instance, new RandomCrossover<BoolVector>()
        ];
        var cardinality = new BoolVectorCardinality(3);

        unchanged.ShouldAllBe(contract => contract.Ensures(cardinality) == true && !contract.Restores(cardinality));
        new BitFlipMutator().Then(new RestoreCardinality().AsMutator(), new NoChangeOperator<Mutation, BoolVector>()).Restores(cardinality).ShouldBeTrue();
    }

    [Fact]
    public void Verification_ReportsARestoredInvariantThatIsNotEnsured()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(6, 3);

        OperatorContractVerification.Verify(new RestoresOnly(), space, [], static candidate => candidate)
            .Single().ShouldContain("restores");
    }

    private static string Check(IConfigurationNode node)
    {
        var report = SearchConfigurationValidation.Validate(node, new FixedCardinalityBoolVectorSearchSpace(6, 3));
        return string.Join(",", report.Diagnostics.Select(diagnostic => diagnostic.Location.ToString()));
    }

    // null: some stage states nothing and no later stage restores the invariant
    [Theory]
    [InlineData("", null)]
    [InlineData("keeps", true)]
    [InlineData("breaks", false)]
    [InlineData("silent", null)]
    [InlineData("breaks restores", true)]
    [InlineData("silent restores", true)]
    [InlineData("breaks restores keeps", true)]
    [InlineData("breaks restores silent", null)]
    [InlineData("silent breaks", false)]
    [InlineData("restores breaks", false)]
    [InlineData("breaks silent", false)]
    public void ASequence_EnsuresWhatItsLastStagesLeave(string stages, bool? expected)
    {
        OperatorContractComposition.EnsuresInSequence(Stages(stages), new BoolVectorCardinality(3)).ShouldBe(expected);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("keeps", false)]
    [InlineData("restores", true)]
    [InlineData("breaks restores keeps", true)]
    [InlineData("restores silent", false)]
    [InlineData("restores breaks", false)]
    public void ASequence_RestoresWhatNoLaterStageCanBreak(string stages, bool expected)
    {
        OperatorContractComposition.RestoresInSequence(Stages(stages), new BoolVectorCardinality(3)).ShouldBe(expected);
    }

    private static IReadOnlyList<IOperator> Stages(string names)
    {
        return [.. names.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(name => new Stage(name))];
    }

    private sealed record Stage(string Name) : IOperator, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => Name switch { "silent" => null, "breaks" => false, _ => true };

        public bool Restores(ICandidateInvariant<BoolVector> invariant) => Name == "restores";
    }

    private sealed record RestoresOnly : IOperator, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => null;

        public bool Restores(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorCardinality;
    }

    private sealed record TwoSteps(IOperator<Mutation, BoolVector> First, IOperator<Mutation, BoolVector> Second)
        : Operator<Mutation, BoolVector>, IOperatorContract<BoolVector>, ISequentialOperator
    {
        public override IReadOnlyList<IParameter> GetParameters() =>
        [
            .. base.GetParameters(),
            new Parameter<TwoSteps, IOperator<Mutation, BoolVector>>(nameof(First), static owner => owner.First, static (owner, value) => owner with { First = value }),
            new Parameter<TwoSteps, IOperator<Mutation, BoolVector>>(nameof(Second), static owner => owner.Second, static (owner, value) => owner with { Second = value })
        ];

        public IReadOnlyList<IOperator> Stages => [First, Second];

        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

        public ValueArray<ICandidateInvariant<BoolVector>> Requires => OperatorContractComposition.RequiresInSequence<BoolVector>(Stages);

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<BoolVector, TSearchSpace, TProblem, TSearchState> scope) =>
            throw new NotSupportedException("Only validated.");
    }

    private sealed record NeedsTwoAndBreaks : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorCardinality ? false : null;

        public ValueArray<ICandidateInvariant<BoolVector>> Requires => [new BoolVectorMinimumSetElements(2)];

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => throw new NotSupportedException("Only validated.");
    }

    private sealed record RandomFixed : SingleCandidateCreator<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => true;

        public override BoolVector CreateCandidate(IRandomNumberGenerator random) => throw new NotSupportedException("Only validated.");
    }

    private sealed record NeedsTwo : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorCardinality ? true : null;

        public ValueArray<ICandidateInvariant<BoolVector>> Requires => [new BoolVectorMinimumSetElements(2)];

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => throw new NotSupportedException("Only validated.");
    }

    private sealed record RestoreCardinality : SingleCandidateRefiner<BoolVector, FixedCardinalityBoolVectorSearchSpace>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorLength or BoolVectorCardinality ? true : null;

        public bool Restores(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorCardinality;

        public override BoolVector RefineCandidate(BoolVector candidate, IRandomNumberGenerator random, FixedCardinalityBoolVectorSearchSpace searchSpace) =>
            throw new NotSupportedException("Only validated.");
    }
}
