using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.MetaOptimization;

namespace HEAL.HeuristicLib.Tests.Experimental.Problems.MetaOptimization;

public class TunableTests
{
    private static readonly GaussianMutator Gaussian = new(positions: 0.2, mutationStrength: 0.15);
    private static readonly PolynomialMutator Polynomial = new();

    private static GeneticAlgorithm<RealVector> Ga()
    {
        return new()
        {
            Creator = new HeuristicLib.Encodings.RealVectors.UniformDistributedCreator(),
            Crossover = SelectFirstParentCrossover<RealVector>.Instance,
            Mutator = Gaussian,
            Selector = new TournamentSelector<RealVector>(3),
        };
    }

    [Fact]
    public void SearchSpace_HoldsOneRealPositionPerRealParameterAndOneIntegerPositionPerIntegerOrChoice()
    {
        var tunable = Ga().AsTunable()
            .VaryBy("MutationRate", ParameterRange.Between(0.0, 1.0))
            .VaryBy("Selector.TournamentSize", ParameterRange.Between(2, 8))
            .VaryBy("Mutator", ParameterRange.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial))
            .VaryBy("Mutator.MutationStrength", ParameterRange.Between(0.01, 0.5));

        var searchSpace = tunable.SearchSpace;

        searchSpace.SearchSpace1.Minimum.ShouldBe(new RealVector(0.0, 0.01));
        searchSpace.SearchSpace1.Maximum.ShouldBe(new RealVector(1.0, 0.5));
        searchSpace.SearchSpace2.Minimum.ShouldBe(new IntegerVector(2, 0));
        searchSpace.SearchSpace2.Maximum.ShouldBe(new IntegerVector(8, 1));
        tunable.Paths.ShouldBe(["MutationRate", "Selector.TournamentSize", "Mutator", "Mutator.MutationStrength"]);
        tunable.SearchSpace.ShouldBeSameAs(searchSpace);
    }

    [Fact]
    public void Decode_SetsEachPathFromItsPositionInOrder()
    {
        var tunable = Ga().AsTunable()
            .VaryBy("MutationRate", ParameterRange.Between(0.0, 1.0))
            .VaryBy("Selector.TournamentSize", ParameterRange.Between(2, 8))
            .VaryBy("Mutator.MutationStrength", ParameterRange.Between(0.01, 0.5));

        var algorithm = tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(new RealVector(0.25, 0.4), new IntegerVector(5)));

        algorithm.ShouldBe(Ga() with
        {
            MutationRate = 0.25,
            Selector = new TournamentSelector<RealVector>(5),
            Mutator = Gaussian with { MutationStrength = 0.4 }
        });
    }

    [Fact]
    public void ComposedPaths_VaryTheSameParametersAsTheirText()
    {
        var byText = Ga().AsTunable()
            .VaryBy("MutationRate", ParameterRange.Between(0.0, 1.0))
            .VaryBy("Selector.TournamentSize", ParameterRange.Between(2, 8))
            .VaryBy("Mutator.MutationStrength", ParameterRange.Between(0.01, 0.5));
        var composed = Ga().AsTunable()
            .VaryBy(GeneticAlgorithm<RealVector>.MutationRateParameter, ParameterRange.Between(0.0, 1.0))
            .VaryBy(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), ParameterRange.Between(2, 8))
            .VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter), ParameterRange.Between(0.01, 0.5));
        var genotype = new CompositeCandidate<RealVector, IntegerVector>(new RealVector(0.25, 0.4), new IntegerVector(5));

        composed.Paths.ShouldBe(byText.Paths);
        composed.SearchSpace.ShouldBe(byText.SearchSpace);
        composed.Decode(genotype).ShouldBe(byText.Decode(genotype));
    }

    [Fact]
    public void ANullableSettingVariesByPathAndByText()
    {
        var byText = Ga().AsTunable().VaryBy("MaximumGenerations", ParameterRange.Between(1, 10));
        var composed = Ga().AsTunable().VaryBy(GeneticAlgorithm<RealVector>.MaximumGenerationsParameter, ParameterRange.Between(1, 10));
        var genotype = new CompositeCandidate<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector(4));

        composed.Decode(genotype).ShouldBe(Ga() with { MaximumGenerations = 4 });
        byText.Decode(genotype).ShouldBe(composed.Decode(genotype));
    }

    [Fact]
    public void DescriptorsAndPathsOfAnAncestorTypeVaryADerivedAlgorithm()
    {
        var prototype = new DerivedAlgorithm
        {
            Creator = Ga().Creator,
            Crossover = Ga().Crossover,
            Mutator = Gaussian,
            Selector = Ga().Selector
        };
        var tunable = prototype.AsTunable()
            .VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, ParameterRange.Between(1, 100))
            .VaryBy(GeneticAlgorithm<RealVector>.MaximumGenerationsParameter, ParameterRange.Between(1, 10))
            .VaryBy(GeneticAlgorithm<RealVector>.SelectorParameter.Then(TournamentSelector<RealVector>.TournamentSizeParameter), ParameterRange.Between(2, 8));

        DerivedAlgorithm algorithm = tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector(50, 4, 5)));

        algorithm.ShouldBe(prototype with { PopulationSize = 50, MaximumGenerations = 4, Selector = new TournamentSelector<RealVector>(5) });
    }

    private sealed record DerivedAlgorithm : GeneticAlgorithm<RealVector>;

    [Fact]
    public void ACountOrFractionVariesOverCountsOrFractions()
    {
        var counts = Ga().AsTunable().VaryBy("Mutator.Positions", ParameterRange.Between(1, 3));
        var fractions = Ga().AsTunable().VaryBy("Mutator.Positions", ParameterRange.Between(0.1, 1.0));

        counts.Decode(new CompositeCandidate<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector(1)))
            .Mutator.ShouldBe(Gaussian with { Positions = 1 });
        fractions.Decode(new CompositeCandidate<RealVector, IntegerVector>(new RealVector(1.0), new IntegerVector(Enumerable.Empty<int>())))
            .Mutator.ShouldBe(Gaussian with { Positions = 1.0 });
    }

    [Fact]
    public void AComposedPathTakesBoundsForACountOrFraction()
    {
        var tunable = Ga().AsTunable()
            .VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.PositionsParameter), ParameterRange.Between(1, 3));

        tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector(2)))
            .Mutator.ShouldBe(Gaussian with { Positions = 2 });
    }

    // Each mutator declares its own Positions descriptor, so only a name fits both.
    [Fact]
    public void Decode_FollowsANameToTheConfigurationAnEarlierChoicePlaced()
    {
        var mutators = Ga().AsTunable().VaryBy("Mutator", ParameterRange.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial));
        var range = ParameterRange.Between(0.1, 1.0);
        var byText = mutators.VaryBy("Mutator.Positions", range);
        var byName = mutators.VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then("Positions"), range);
        var byDescriptor = mutators.VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.PositionsParameter), range);
        var genotype = new CompositeCandidate<RealVector, IntegerVector>(new RealVector(0.4), new IntegerVector(1));

        byText.Decode(genotype).Mutator.ShouldBe(Polynomial with { Positions = 0.4 });
        byName.Decode(genotype).Mutator.ShouldBe(Polynomial with { Positions = 0.4 });
        Should.Throw<ArgumentException>(() => byDescriptor.Decode(genotype))
            .Message.ShouldContain("names a Positions descriptor that PolynomialMutator at 'Mutator' does not declare");
    }

    [Fact]
    public void Decode_ReportsAPathAnEarlierChoiceRemoved()
    {
        var tunable = Ga().AsTunable()
            .VaryBy("Mutator", ParameterRange.OneOf<IOperator<Mutation, RealVector>>(Gaussian, Polynomial))
            .VaryBy("Mutator.MutationStrength", ParameterRange.Between(0.01, 0.5));

        Should.Throw<ArgumentException>(() => tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(new RealVector(0.1), new IntegerVector(1))))
            .Message.ShouldContain("Mutator.MutationStrength");
    }

    // The exponential of the logarithm is above 10 and below the largest double.
    [Fact]
    public void LogBetween_ReachesBothBoundsExactly()
    {
        var tunable = Ga().AsTunable().VaryBy("MutationRate", ParameterRange.LogBetween(10.0, double.MaxValue));
        var reals = tunable.SearchSpace.SearchSpace1;

        tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(reals.Minimum, new IntegerVector(Enumerable.Empty<int>()))).MutationRate.ShouldBe(10.0);
        tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(reals.Maximum, new IntegerVector(Enumerable.Empty<int>()))).MutationRate.ShouldBe(double.MaxValue);
    }

    [Fact]
    public void LogBetween_SearchesOrdersOfMagnitudeEvenly()
    {
        var tunable = Ga().AsTunable()
            .VaryBy("PopulationSize", ParameterRange.LogBetween(1, 100))
            .VaryBy("Mutator.MutationStrength", ParameterRange.LogBetween(0.01, 1.0));
        var minimum = tunable.SearchSpace.SearchSpace1.Minimum;
        var maximum = tunable.SearchSpace.SearchSpace1.Maximum;

        var lowest = Decode(minimum);
        var middle = Decode((minimum + maximum) / 2.0);
        var highest = Decode(maximum);

        lowest.PopulationSize.ShouldBe(1);
        middle.PopulationSize.ShouldBe(7);
        highest.PopulationSize.ShouldBe(100);
        Strength(lowest).ShouldBe(0.01, 1e-12);
        Strength(middle).ShouldBe(0.1, 1e-12);
        Strength(highest).ShouldBe(1.0, 1e-12);

        GeneticAlgorithm<RealVector> Decode(RealVector reals)
        {
            return tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(reals, new IntegerVector(Enumerable.Empty<int>())));
        }

        static double Strength(GeneticAlgorithm<RealVector> algorithm) => ((GaussianMutator)algorithm.Mutator).MutationStrength;
    }

    [Fact]
    public void OneOf_SearchesTheListedNumbers()
    {
        var tunable = Ga().AsTunable().VaryBy("Selector.TournamentSize", ParameterRange.OneOf(2, 3, 5, 8));

        var algorithm = tunable.Decode(new CompositeCandidate<RealVector, IntegerVector>(new RealVector(Enumerable.Empty<double>()), new IntegerVector(2)));

        tunable.SearchSpace.SearchSpace2.Maximum.ShouldBe(new IntegerVector(3));
        algorithm.Selector.ShouldBe(new TournamentSelector<RealVector>(5));
    }

    [Fact]
    public void TunablesOverTheSameRangesAreEqual()
    {
        var tunable = Ga().AsTunable();

        tunable.VaryBy("Elites", ParameterRange.OneOf(1, 2)).ShouldBe(tunable.VaryBy("Elites", ParameterRange.OneOf(1, 2)));
        tunable.VaryBy("Elites", ParameterRange.Between(1, 2)).ShouldNotBe(tunable.VaryBy("Elites", ParameterRange.OneOf(1, 2)));
    }

    [Fact]
    public void AsProblem_ScoresTheDecodedOperatorWithTheSuppliedRandomness()
    {
        var problem = Gaussian.AsTunable()
            .VaryBy("MutationStrength", ParameterRange.Between(0.01, 0.5))
            .VaryBy("Positions", ParameterRange.Between(1, 3))
            .AsProblem(SingleObjective.Maximize, (mutator, random, _) => new ObjectiveVector(mutator.MutationStrength, mutator.Positions == 2 ? 1.0 : 0.0, random.NextDouble()));
        var candidate = new CompositeCandidate<RealVector, IntegerVector>(new RealVector(0.4), new IntegerVector(2));

        var score = problem.Evaluate(candidate, RandomNumberGenerator.Create(1), TestContext.Current.CancellationToken);

        score.ShouldBe(new ObjectiveVector(0.4, 1.0, RandomNumberGenerator.Create(1).NextDouble()));
        problem.Objective.ShouldBe(SingleObjective.Maximize);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AsProblem_CanBeSearchedWithRealOrIntegerParametersOnly(bool strength, bool size)
    {
        var tunable = Ga().AsTunable();
        if (strength)
            tunable = tunable.VaryBy("Mutator.MutationStrength", ParameterRange.Between(0.01, 0.5));
        if (size)
            tunable = tunable.VaryBy("PopulationSize", ParameterRange.Between(1, 100));
        var problem = tunable.AsProblem(SingleObjective.Minimize, (algorithm, _, _) => algorithm.PopulationSize + ((GaussianMutator)algorithm.Mutator).MutationStrength);
        var tuner = HillClimber.Create(
            problem.SearchSpace.CombineCreators(new HeuristicLib.Encodings.RealVectors.UniformDistributedCreator(), new HeuristicLib.Encodings.IntegerVectors.UniformDistributedCreator()),
            problem.SearchSpace.CombineMutators(Polynomial, new HeuristicLib.Encodings.IntegerVectors.UniformMutator()),
            batchSize: 4);

        var best = tuner.TerminatedAfterIterations(5)
            .RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .EvaluatedCandidate;

        problem.SearchSpace.Contains(best.Candidate).ShouldBeTrue();
    }

    [Fact]
    public void AsProblem_CancelingTheSearchCancelsTheRunItScores()
    {
        using var cancellation = new CancellationTokenSource();
        var scored = new CancelingProblem(cancellation);
        var problem = Ga().AsTunable()
            .VaryBy("Mutator.MutationStrength", ParameterRange.Between(0.01, 0.5))
            .AsProblem(SingleObjective.Minimize, (algorithm, random, ct) => algorithm.RunToCompletion(scored, random, cancellationToken: ct).Population.EvaluatedCandidates[0].ObjectiveVector);
        var run = HillClimber.Create(
            problem.SearchSpace.CombineCreators(new HeuristicLib.Encodings.RealVectors.UniformDistributedCreator(), new HeuristicLib.Encodings.IntegerVectors.UniformDistributedCreator()),
            problem.SearchSpace.CombineMutators(Polynomial, new HeuristicLib.Encodings.IntegerVectors.UniformMutator()))
            .CreateRun(problem, RandomNumberGenerator.Create(1), cancellationToken: cancellation.Token);

        Should.Throw<OperationCanceledException>(() => run.Complete());

        scored.Evaluations.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // Cancels the search from inside the run being scored.
    private sealed class CancelingProblem(CancellationTokenSource cancellation) : RealVectorProblem<CancelingProblem>(SingleObjective.Minimize, new BoundedRealVectorSearchSpace(2, 0, 1))
    {
        public int Evaluations { get; private set; }

        public override ObjectiveVector Evaluate(RealVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            Evaluations++;
            cancellation.Cancel();
            return 0.0;
        }
    }

    [Fact]
    public void VaryBy_RejectsAnUnknownPathAndValuesOfAnotherType()
    {
        Should.Throw<ArgumentException>(() => Ga().AsTunable().VaryBy("Selector.Size", ParameterRange.Between(1, 2))).Message.ShouldContain("does not name a parameter");
        Should.Throw<ArgumentException>(() => Ga().AsTunable().VaryBy("PopulationSize", ParameterRange.Between(0.5, 1.5))).Message.ShouldContain("'PopulationSize' is declared as Int32; state bounds of that type");
        Should.Throw<ArgumentException>(() => Ga().AsTunable().VaryBy("MaximumGenerations", ParameterRange.Between(0.5, 1.5))).Message.ShouldContain("'MaximumGenerations' is declared as Int32; state bounds of that type");
        Should.Throw<ArgumentException>(() => Ga().AsTunable().VaryBy("Mutator", ParameterRange.Between(1, 2))).Message.ShouldContain("list its values with ParameterRange.OneOf");
        Should.Throw<ArgumentException>(() => Ga().AsTunable().VaryBy("Mutator", ParameterRange.OneOf("gaussian"))).Message.ShouldContain("Mutator");
        var repeated = Ga() with { Evaluator = Ga().Evaluator.AsRepeated(2) };
        Should.Throw<ArgumentException>(() => repeated.AsTunable().VaryBy(GeneticAlgorithm<RealVector>.EvaluatorParameter.Then(RepeatingEvaluator<RealVector>.RepetitionsParameter), ParameterRange.Between(0.5, 1.5)))
            .Message.ShouldContain("'Evaluator.Repetitions' is declared as Int32; state bounds of that type");
    }

    // A descriptor of the same name is still another parameter, as it is for a composed path.
    [Fact]
    public void VaryBy_RejectsADescriptorThePrototypeDoesNotDeclare()
    {
        var undeclared = new Parameter<GeneticAlgorithm<RealVector>, int>("PopulationSize", static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

        Should.Throw<ArgumentException>(() => Ga().AsTunable().VaryBy(undeclared, ParameterRange.Between(1, 100))).Message.ShouldContain("names a PopulationSize descriptor that GeneticAlgorithm<RealVector> at the root does not declare");
        Ga().AsTunable().VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, ParameterRange.Between(1, 100)).Paths.ShouldBe(["PopulationSize"]);
    }

    [Fact]
    public void ParameterRange_RejectBoundsThatHoldNoValue()
    {
        Should.Throw<ArgumentException>(() => ParameterRange.Between(double.NaN, 1.0)).ParamName.ShouldBe("minimum");
        Should.Throw<ArgumentException>(() => ParameterRange.Between(0.0, double.NaN)).ParamName.ShouldBe("maximum");
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.Between(0.5, 0.1));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.Between(8, 2));
        Should.Throw<ArgumentException>(() => ParameterRange.OneOf<int>());
    }

    [Fact]
    public void LogBetween_RejectsBoundsWithoutALogarithm()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.LogBetween(0, 10));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.LogBetween(0.0, 1.0));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.LogBetween(double.NaN, 1.0));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.LogBetween(0.1, double.PositiveInfinity));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.LogBetween(0.1, double.NaN));
        Should.Throw<ArgumentOutOfRangeException>(() => ParameterRange.LogBetween(0.5, 0.1));
    }
}
