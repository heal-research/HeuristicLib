using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Usage;

/// <summary>
/// Validating a configuration before a run starts. The walk reaches every operator a run would reach, including
/// operators nested inside composed ones, and reports each incompatibility with the path that leads to it.
/// </summary>
/// <remarks>
/// Creating a run validates by default, so a configuration reported here does not start. Passing
/// <c>validate: false</c> opts out, for an author deliberately running a configuration whose declared contracts do not
/// hold yet. Calling <c>Validate</c> directly is still worthwhile when the answer is wanted without a run, or wanted
/// as a report rather than as an exception.
/// </remarks>
public class PreflightValidationSpecs
{
    private static FixedCardinalityBoolVectorSearchSpace Constrained => new(length: 4, cardinality: 2);

    private static BoolVectorSearchSpace Unconstrained => new(Length: 4);

    /// <summary>
    /// An operator nested inside a composition is found, and the diagnostic says which one and why.
    /// </summary>
    [Fact]
    public void ValidatingAComposedOperator_ReportsTheNestedOperatorThatCannotBeUsed()
    {
        var pipeline = PipelineMutator.Create(new BitSwapMutator(), new FlipOneBitMutator());

        var report = SearchConfigurationValidation.Validate(pipeline, Constrained);

        report.IsValid.ShouldBeFalse();
        var diagnostic = report.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Code.ShouldBe(ValidationCodes.IncompatibleInvariant);
        diagnostic.Path.ShouldBe("ChildOperators[1]");
        diagnostic.Message.ShouldContain(nameof(FlipOneBitMutator));
        diagnostic.Message.ShouldContain("Cardinality(2)");
    }

    /// <summary>
    /// The same configuration is valid over the wider space, because there the invariant it fails to preserve is not
    /// required of members.
    /// </summary>
    [Fact]
    public void TheSameConfiguration_IsValidOverTheWiderSpace()
    {
        var pipeline = PipelineMutator.Create(new BitSwapMutator(), new FlipOneBitMutator());

        SearchConfigurationValidation.Validate(pipeline, Unconstrained).IsValid.ShouldBeTrue();
    }

    /// <summary>
    /// Every failure is reported, not only the first, so one validation pass tells a user everything to fix.
    /// </summary>
    [Fact]
    public void ValidationReportsEveryFailure_AndThrowingListsThemAll()
    {
        var pipeline = PipelineMutator.Create(new FlipOneBitMutator(), new SwapSecondTrueMutator());

        var report = SearchConfigurationValidation.Validate(pipeline, Unconstrained);

        var diagnostic = report.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe("ChildOperators[1]");
        diagnostic.Message.ShouldContain(nameof(SwapSecondTrueMutator));

        var exception = Should.Throw<InvalidOperationException>(report.ThrowIfInvalid);
        exception.Message.ShouldContain("AtLeastSet(2)");
    }

    /// <summary>
    /// A search space that states no invariants checks nothing, so every configuration written before invariants
    /// existed validates unchanged. Adopting invariant checking is a per space decision.
    /// </summary>
    [Fact]
    public void AnAlgorithmOverASpaceWithoutInvariants_ValidatesUnchanged()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = GeneticAlgorithm.For(problem, populationSize: 20, maximumGenerations: 5);

        algorithm.Validate(problem).IsValid.ShouldBeTrue();
        Should.NotThrow(() => algorithm.ValidateAndThrow(problem));
    }

    /// <summary>
    /// What a caller writes: validate the configuration against the problem, then run it. One call answers for the
    /// whole algorithm, and a clean report is the go ahead.
    /// </summary>
    [Fact]
    public void ValidatingBeforeARun_IsOneCallAgainstTheProblem()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = GeneticAlgorithm.For(problem, populationSize: 20, maximumGenerations: 5);

        var report = algorithm.Validate(problem);

        report.IsValid.ShouldBeTrue();
        report.Diagnostics.ShouldBeEmpty();

        var result = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        result.Population.EvaluatedCandidates.ShouldNotBeEmpty();
    }

    /// <summary>
    /// Resolution itself does not check invariants, which is what the check at run creation is protecting against: an operator
    /// that does not preserve a search space's invariant builds and runs perfectly well, and produces candidates the
    /// space would reject.
    /// </summary>
    /// <remarks>
    /// Reaching the executor directly, as here, bypasses run creation and therefore the check. That is the
    /// behavior a caller opts into with <c>validate: false</c>, stated as a mechanism rather than as a default.
    /// </remarks>
    [Fact]
    public void ResolvingDoesNotCheckInvariants_SoAnUncheckedConfigurationLeavesTheSearchSpace()
    {
        var mutator = new FlipOneBitMutator();
        SearchConfigurationValidation.Validate(mutator, Constrained).IsValid.ShouldBeFalse();

        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<BoolVector, FixedCardinalityBoolVectorSearchSpace, IProblem<BoolVector, FixedCardinalityBoolVectorSearchSpace>>(mutator, ConstrainedProblem());
        var inSpace = BoolVector.Create(true, true, false, false);
        Constrained.Contains(inSpace).ShouldBeTrue();

        var mutated = executor.Mutate([inSpace], RandomNumberGenerator.Create(1))[0];

        // Nothing checked or complained at this level; the candidate simply left the space.
        Constrained.Contains(mutated).ShouldBeFalse();
    }

    /// <summary>
    /// Creating a run checks the whole configuration against the problem's search space, so an operator that declares
    /// it cannot be used there stops the run before it starts instead of quietly leaving the space.
    /// </summary>
    [Fact]
    public void CreatingARun_RefusesAnOperatorTheSearchSpaceRulesOut()
    {
        var problem = ConstrainedProblem();
        var algorithm = new HillClimber<BoolVector>
        {
            Creator = new RandomBoolVectorCreator(),
            Mutator = new FlipOneBitMutator()
        };

        var failure = Should.Throw<InvalidOperationException>(() =>
        {
            algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
        });

        failure.Message.ShouldContain(nameof(FlipOneBitMutator));
        failure.Message.ShouldContain("Cardinality(2)");
    }

    /// <summary>
    /// The check is a default, not a rule. <c>validate: false</c> runs the same configuration, which is what an author
    /// needs while an operator's declared contract is still being worked out.
    /// </summary>
    [Fact]
    public void CreatingARun_SkipsTheCheckWhenAskedTo()
    {
        var problem = ConstrainedProblem();
        var algorithm = new HillClimber<BoolVector>
        {
            Creator = new RandomBoolVectorCreator(),
            Mutator = new FlipOneBitMutator()
        };

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1), validate: false, cancellationToken: TestContext.Current.CancellationToken);

        run.ShouldNotBeNull();
    }

    /// <summary>
    /// A configuration that satisfies the space starts without anything to opt out of, so the default costs a correct
    /// caller nothing but the walk.
    /// </summary>
    [Fact]
    public void CreatingARun_PassesForAConfigurationTheSpaceAccepts()
    {
        var problem = ConstrainedProblem();
        var algorithm = new HillClimber<BoolVector>
        {
            Creator = new FixedCardinalityCreator(),
            Mutator = new BitSwapMutator()
        };

        Should.NotThrow(() => algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1)));
    }

    /// <summary>
    /// The check answers about the run's types, not only about declared invariants, so an operator written for a
    /// different search space is reported even when it declares no invariant contract at all.
    /// </summary>
    /// <remarks>
    /// <see cref="RandomBoolVectorCreator"/> names <see cref="BoolVectorSearchSpace"/>, and
    /// <see cref="FixedCardinalityBoolVectorSearchSpace"/> does not derive from it, so this configuration throws the
    /// moment the run resolves the creator. It is reported before the run starts instead.
    /// </remarks>
    [Fact]
    public void CreatingARun_RefusesAnOperatorWrittenForAnotherSearchSpace()
    {
        var problem = ConstrainedProblem();
        var algorithm = new HillClimber<BoolVector>
        {
            Creator = new RandomBoolVectorCreator(),
            Mutator = new BitSwapMutator()
        };

        var failure = Should.Throw<InvalidOperationException>(
            () => algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1)));

        failure.Message.ShouldContain(nameof(RandomBoolVectorCreator));
        failure.Message.ShouldContain(nameof(FixedCardinalityBoolVectorSearchSpace));

        // Skipping the check does not make the configuration work; it only moves the failure to run start.
        var atRunStart = Record.Exception(
            () => algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(seed: 1), validate: false, cancellationToken: TestContext.Current.CancellationToken));
        atRunStart.ShouldNotBeNull();
        atRunStart.Message.ShouldContain(nameof(RandomBoolVectorCreator));
    }

    /// <summary>
    /// The reason the check reads declarations instead of attempting a resolution: a cycling algorithm resolves its
    /// stages lazily, once per cycle and during the run, so nothing a trial resolve builds up front would ever reach
    /// the operator at fault. Reading what each configuration declares reaches it regardless of when it is built.
    /// </summary>
    [Fact]
    public void CreatingARun_ReachesAnOperatorInsideAnAlgorithmThatResolvesItsStagesLazily()
    {
        var problem = ConstrainedProblem();
        var stage = new HillClimber<BoolVector>
        {
            Creator = new RandomBoolVectorCreator(),
            Mutator = new BitSwapMutator()
        };

        var cycled = stage.CycleWith(stage with { }, maximumCycles: 2);

        var failure = Should.Throw<InvalidOperationException>(
            () => cycled.CreateRun(problem, RandomNumberGenerator.Create(seed: 1)));

        // Named with the path that leads to it, from the outer algorithm down to the stage's own slot.
        failure.Message.ShouldContain(nameof(RandomBoolVectorCreator));
        failure.Message.ShouldContain("Creator");
    }

    /// <summary>
    /// An operator written by a user checks its own settings like a built-in one, and one report lists every setting to
    /// change. A diagnostic's path addresses the setting, so it can be passed to <c>WithParameterValue</c>.
    /// </summary>
    [Fact]
    public void AnOperatorOfYourOwn_ChecksItsSettingsBeforeTheRunStarts()
    {
        var problem = ConstrainedProblem();
        var algorithm = new GeneticAlgorithm<BoolVector>
        {
            Creator = new FixedCardinalityCreator(),
            Crossover = new FirstParentCrossover(),
            Mutator = new RepeatedSwapMutator(Swaps: 0),
            PopulationSize = 0
        };

        var report = algorithm.Validate(problem);

        report.Diagnostics.Select(diagnostic => diagnostic.ToString()).ShouldBe(
        [
            "PopulationSize: must be positive, but is 0",
            "Mutator.Swaps: must be positive, but is 0"
        ]);

        var corrected = report.Diagnostics.Aggregate(algorithm, static (current, diagnostic) => current.WithParameterValue(diagnostic.Path, 4));
        corrected.Validate(problem).IsValid.ShouldBeTrue();
    }

    /// <summary>
    /// A selector that ranks the whole population needs a total order, which a problem that only defines dominance does
    /// not have. The run is refused up front instead of failing at the first selection.
    /// </summary>
    [Fact]
    public void AnObjectiveWithoutATotalOrder_RefusesAnOperatorThatNeedsOne()
    {
        ObjectiveDirection[] directions = [ObjectiveDirection.Minimize, ObjectiveDirection.Maximize];
        var algorithm = new GeneticAlgorithm<BoolVector>
        {
            Creator = new FixedCardinalityCreator(),
            Crossover = new FirstParentCrossover(),
            Mutator = new BitSwapMutator(),
            Selector = new LinearRankSelector<BoolVector>(),
            Elites = 0
        };

        algorithm.Validate(FuncProblem.Create((BoolVector _) => 0.0, Constrained, MultiObjective.Create(directions)))
            .Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Selector");
        algorithm.Validate(FuncProblem.Create((BoolVector _) => 0.0, Constrained, MultiObjective.Lexicographic(directions, order: null)))
            .IsValid.ShouldBeTrue();
    }

    /// <summary>
    /// A selector that serves one objective only selects on one objective of a problem with several through
    /// <c>OnObjective</c>. An index of an objective the problem does not have is reported on the setting to change.
    /// </summary>
    [Fact]
    public void ASelectorForOneObjective_SelectsOnOneObjectiveOfSeveral()
    {
        var problem = FuncProblem.Create((BoolVector _) => 0.0, Constrained, MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize));
        var algorithm = new GeneticAlgorithm<BoolVector>
        {
            Creator = new FixedCardinalityCreator(),
            Crossover = new FirstParentCrossover(),
            Mutator = new BitSwapMutator(),
            Selector = new ProportionalSelector<BoolVector>(),
            Elites = 0
        };

        algorithm.Validate(problem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Selector");
        (algorithm with { Selector = new ProportionalSelector<BoolVector>().OnObjective(1) }).Validate(problem).IsValid.ShouldBeTrue();
        (algorithm with { Selector = new ProportionalSelector<BoolVector>().OnObjective(2) }).Validate(problem)
            .Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Selector.Objective");
    }

    private sealed record RepeatedSwapMutator(int Swaps) : SingleCandidateMutator<BoolVector, FixedCardinalityBoolVectorSearchSpace>
    {
        public static Parameter<RepeatedSwapMutator, int> SwapsParameter { get; } =
            new(nameof(Swaps), static mutator => mutator.Swaps, static (mutator, value) => mutator with { Swaps = value });

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), SwapsParameter];

        protected override void Validate(ValidationContext context)
        {
            base.Validate(context);
            context.Require(Swaps > 0, SwapsParameter, "must be positive");
        }

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random, FixedCardinalityBoolVectorSearchSpace searchSpace)
        {
            for (var swap = 0; swap < Swaps; swap++)
                parent = BitSwapMutator.Mutate(parent, random, searchSpace);
            return parent;
        }
    }

    /// <summary>
    /// A composed operator answers for what it composes without any code of its own, so the check reaches a selector
    /// inside an elitist selection the same way it reaches the slots of the algorithm.
    /// </summary>
    [Fact]
    public void CreatingARun_ReachesAnOperatorInsideAComposedOperator()
    {
        var problem = ConstrainedProblem();
        var algorithm = new GeneticAlgorithm<BoolVector>
        {
            Creator = new FixedCardinalityCreator(),
            Crossover = new FirstParentCrossover(),
            Mutator = new BitSwapMutator(),
            Selector = new WiderSpaceSelector().CombinedWithElites(),
            PopulationSize = 4,
            MaximumGenerations = 1
        };

        var failure = Should.Throw<InvalidOperationException>(
            () => algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1)));

        failure.Message.ShouldContain(nameof(WiderSpaceSelector));
        failure.Message.ShouldContain("SelectorForRemaining");
    }

    private sealed record FirstParentCrossover : SingleCandidateCrossover<BoolVector>
    {
        public override BoolVector CrossParents(Parents<BoolVector> parents, IRandomNumberGenerator random) => parents.Parent1;
    }

    /// <summary>A selector written for the space without the cardinality, which the constrained space does not derive from.</summary>
    private sealed record WiderSpaceSelector : StatelessSelector<BoolVector, BoolVectorSearchSpace>
    {
        public override IReadOnlyList<EvaluatedCandidate<BoolVector>> Select(IReadOnlyList<EvaluatedCandidate<BoolVector>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, BoolVectorSearchSpace searchSpace) =>
            population;
    }

    /// <summary>A creator that really is written for the constrained space, unlike the library's bool vector creator.</summary>
    private sealed record FixedCardinalityCreator
        : SingleCandidateCreator<BoolVector, FixedCardinalityBoolVectorSearchSpace>
    {
        public override BoolVector CreateCandidate(IRandomNumberGenerator random, FixedCardinalityBoolVectorSearchSpace searchSpace) =>
            BoolVector.Create(Enumerable.Range(0, searchSpace.Length).Select(index => index < searchSpace.Cardinality));
    }

    private static FuncProblem<BoolVector, FixedCardinalityBoolVectorSearchSpace> ConstrainedProblem() =>
        FuncProblem.Create(
            (BoolVector candidate) => candidate.Count,
            Constrained,
            SingleObjective.Minimize);

    /// <summary>
    /// The same call also answers whether every operator can be built for this run at all, which is where problem
    /// compatibility is decided: an operator written for one problem is refused over another.
    /// </summary>
    [Fact]
    public void Validating_AlsoReportsAnOperatorThatCannotBeBuiltForTheProblem()
    {
        // A permutation problem the crossover was not written for. Over a TravelingSalesmanProblem it would bind.
        var problem = FuncProblem.Create(
            (Permutation candidate) => candidate[0],
            new PermutationSearchSpace(5),
            SingleObjective.Minimize);
        var algorithm = new GeneticAlgorithm<Permutation>
        {
            Creator = new RandomPermutationCreator(),
            Crossover = new TravellingSalesmanSpecificCrossover(),
            Mutator = new InversionMutator(),
            PopulationSize = 8,
            MaximumGenerations = 2
        };

        var report = algorithm.Validate(problem);

        report.IsValid.ShouldBeFalse();
        report.Diagnostics.ShouldContain(diagnostic => diagnostic.Message.Contains(nameof(TravellingSalesmanSpecificCrossover)));
    }

    /// <summary>An operator that reads its problem, so it only fits a run over that problem.</summary>
    private sealed record TravellingSalesmanSpecificCrossover
        : SingleCandidateCrossover<Permutation, PermutationSearchSpace, TravelingSalesmanProblem>
    {
        public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random, PermutationSearchSpace searchSpace, TravelingSalesmanProblem problem) =>
            parents.Parent1;
    }
}
