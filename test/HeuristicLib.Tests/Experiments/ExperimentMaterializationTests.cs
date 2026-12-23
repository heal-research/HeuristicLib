using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experiments;

public class ExperimentMaterializationTests
{
    [Fact]
    public void GridExposesItsPrototypeAndHasNoDimensionsInitially()
    {
        var prototype = ExperimentTestSupport.CreateGeneticAlgorithm();
        var grid = prototype.AsParameterGrid();

        grid.Prototype.ShouldBeSameAs(prototype);
        grid.Dimensions.ShouldBeEmpty();
    }

    [Fact]
    public void GridExposesDescriptorNameAndLambdaDimensionsInDeclarationOrder()
    {
        var prototype = ExperimentTestSupport.CreateGeneticAlgorithm();
        var size = GeneticAlgorithm<RealVector>.PopulationSizeParameter;
        var rate = GeneticAlgorithm<RealVector>.MutationRateParameter;
        var grid = prototype.AsParameterGrid()
            .VaryBy(size, [40, 20])
            .VaryBy(rate.Name, [0.3, 0.1])
            .VaryBy([1, 2], (algorithm, elites) => algorithm with { Elites = elites });

        var dimensions = grid.Dimensions;

        dimensions.Count.ShouldBe(3);
        dimensions[0].Parameter.ShouldBeSameAs(size);
        dimensions[0].Values.ShouldBe([40, 20]);
        dimensions[1].Parameter.ShouldBeSameAs(rate);
        dimensions[1].Values.ShouldBe([0.3, 0.1]);
        dimensions[2].Parameter.ShouldBeNull();
        dimensions[2].Values.ShouldBe([1, 2]);
    }

    [Fact]
    public void GridExposesRepeatedVariationOfAParameterAsSeparateDimensions()
    {
        var prototype = ExperimentTestSupport.CreateGeneticAlgorithm();
        var size = GeneticAlgorithm<RealVector>.PopulationSizeParameter;
        var grid = prototype.AsParameterGrid().VaryBy(size, [20, 40]).VaryBy(size.Name, [60]);

        grid.Dimensions.ShouldBe([("PopulationSize", size, [20, 40]), ("PopulationSize", size, [60])]);
    }

    [Fact]
    public void ExperimentExposesItsGridsInSuppliedOrder()
    {
        var first = new AdditiveStepAlgorithm(10).AsParameterGrid();
        var second = new AdditiveStepAlgorithm(20).AsParameterGrid();
        var experiment = Experiment.Create([second, first]);

        experiment.Grids.ShouldBe([second, first]);
    }

    [Fact]
    public void ParameterCandidatesDecodeInCartesianOrderAcrossGrids()
    {
        var prototype = new AdditiveStepAlgorithm(0);
        var first = prototype.AsParameterGrid()
            .VaryBy([10, 20], (algorithm, tens) => algorithm with { Increment = tens })
            .VaryBy([1, 2], (algorithm, ones) => algorithm with { Increment = algorithm.Increment + ones });
        var last = prototype.AsParameterGrid()
            .VaryBy([70, 80], (algorithm, value) => algorithm with { Increment = value })
            .VaryBy([1, 2], (algorithm, ones) => algorithm with { Increment = algorithm.Increment + ones });
        var experiment = Experiment.Create([first, new AdditiveStepAlgorithm(50).AsParameterGrid(), new AdditiveStepAlgorithm(60).AsParameterGrid(), last]);

        var trials = ExperimentTestSupport.CreateRun(experiment).Trials;

        trials.Select(trial => (trial.ParameterCandidateIndex, trial.Algorithm.Increment, trial.Repetition)).ShouldBe([
            (0, 11, 0), (1, 12, 0), (2, 21, 0), (3, 22, 0), (4, 50, 0),
            (5, 60, 0), (6, 71, 0), (7, 72, 0), (8, 81, 0), (9, 82, 0)
        ]);
        Enumerable.Range(0, trials.Length).Select(index => experiment.Decode(index).Algorithm.Increment)
            .ShouldBe(trials.Select(trial => trial.Algorithm.Increment));
    }

    [Fact]
    public void DescriptorNameAndLambdaProduceEqualConfigurations()
    {
        var algorithm = ExperimentTestSupport.CreateGeneticAlgorithm();
        var problem = new TestFunctionProblem(new RastriginFunction(2));
        var byDescriptor = algorithm.AsParameterGrid().VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, [20, 40]);
        var byName = algorithm.AsParameterGrid().VaryBy("PopulationSize", [20, 40]);
        var byLambda = algorithm.AsParameterGrid().VaryBy([20, 40], (configuration, size) => configuration with { PopulationSize = size });

        var descriptorRun = Experiment.Create(byDescriptor).CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var nameRun = Experiment.Create(byName).CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var lambdaRun = Experiment.Create(byLambda).CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        descriptorRun.Trials.Select(trial => trial.Algorithm).ShouldBe(lambdaRun.Trials.Select(trial => trial.Algorithm));
        nameRun.Trials.Select(trial => trial.Algorithm).ShouldBe(descriptorRun.Trials.Select(trial => trial.Algorithm));
        var parameter = GeneticAlgorithm<RealVector>.PopulationSizeParameter;
        nameRun.Trials.SelectMany(trial => trial.Settings).ShouldBe([new ParameterValue("PopulationSize", parameter, 20), new("PopulationSize", parameter, 40)]);
        descriptorRun.Trials.SelectMany(trial => trial.Settings).ShouldBe([new ParameterValue("PopulationSize", parameter, 20), new("PopulationSize", parameter, 40)]);
        lambdaRun.Trials.ShouldAllBe(trial => trial.Settings.IsEmpty);
        byDescriptor.ShouldBe(algorithm.AsParameterGrid().VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, [20, 40]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InheritedParameterPreservesTheConcreteAlgorithmType(bool byName)
    {
        var algorithm = ExperimentTestSupport.CreateGeneticAlgorithm() with { PopulationSize = 20 };
        var interceptor = new IdentityInterceptor<RealVector, PopulationState<RealVector>>();
        var parameter = GeneticAlgorithm<RealVector>.InterceptorParameter;
        var grid = byName ? algorithm.AsParameterGrid().VaryBy(parameter.Name, [interceptor]) : algorithm.AsParameterGrid().VaryBy(parameter, [interceptor]);
        var run = Experiment.Create(grid).CreateRun(new TestFunctionProblem(new RastriginFunction(2)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var trial = run.Trials.Single();
        trial.Algorithm.PopulationSize.ShouldBe(20);
        trial.Algorithm.Interceptor.ShouldBeSameAs(interceptor);
        trial.Settings.Single().ShouldBe(new ParameterValue(parameter.Name, parameter, interceptor));
    }

    [Fact]
    public void LabelsReadFinalSettingsInFirstDeclarationOrderAndBelongToTheirGrid()
    {
        var algorithm = ExperimentTestSupport.CreateGeneticAlgorithm() with { PopulationSize = 20 };
        var size = GeneticAlgorithm<RealVector>.PopulationSizeParameter;
        var rate = GeneticAlgorithm<RealVector>.MutationRateParameter;
        var grid = algorithm.AsParameterGrid()
            .VaryBy(size, [10])
            .VaryBy(rate, [0.2])
            .VaryBy(size.Name, [20])
            .VaryBy([5], (configuration, extra) => configuration with { PopulationSize = configuration.PopulationSize + extra });
        var experiment = Experiment.Create([grid, algorithm.AsParameterGrid()]);

        var run = experiment.CreateRun(new TestFunctionProblem(new RastriginFunction(2)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.Trials[0].Settings.AsEnumerable().ShouldBe([new ParameterValue("PopulationSize", size, 25), new("MutationRate", rate, 0.2)]);
        run.Trials[1].Settings.ShouldBeEmpty();
    }

    [Fact]
    public void ANestedPathVariesAChildSettingAndLabelsItByPath()
    {
        var algorithm = ExperimentTestSupport.CreateGeneticAlgorithm();
        var grid = algorithm.AsParameterGrid()
            .VaryBy("Mutator.MutationStrength", [0.1, 0.3])
            .VaryBy("Selector.TournamentSize", [2]);

        var run = Experiment.Create(grid).CreateRun(new TestFunctionProblem(new RastriginFunction(2)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.Trials.Select(trial => ((GaussianMutator)trial.Algorithm.Mutator).MutationStrength).ShouldBe([0.1, 0.3]);
        run.Trials[1].Settings.Select(setting => (setting.Path, setting.Value)).ShouldBe([("Mutator.MutationStrength", (object?)0.3), ("Selector.TournamentSize", CountOrFraction.FromCount(2))]);
        run.Trials[1].Settings[0].Parameter.ShouldBeSameAs(GaussianMutator.MutationStrengthParameter);
        grid.Dimensions[0].Path.ShouldBe("Mutator.MutationStrength");
    }

    [Fact]
    public void AComposedPathAndItsTextLabelTheSameSetting()
    {
        var strength = GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter);
        var grid = ExperimentTestSupport.CreateGeneticAlgorithm().AsParameterGrid()
            .VaryBy(strength, [0.1, 0.3])
            .VaryBy("Mutator.MutationStrength", [0.2]);

        var run = Experiment.Create(grid).CreateRun(new TestFunctionProblem(new RastriginFunction(2)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.Trials.ShouldAllBe(trial => trial.Settings.Length == 1);
        run.Trials.Select(trial => trial.Settings[0]).ShouldAllBe(setting => setting.Path == "Mutator.MutationStrength" && Equals(setting.Value, 0.2));
        grid.Dimensions.Select(dimension => dimension.Path).ShouldBe(["Mutator.MutationStrength", "Mutator.MutationStrength"]);
    }

    [Fact]
    public void ASettingReadsItsDescriptorFromTheConfigurationTheTrialHolds()
    {
        var pareto = new ParetoCrowdingTournamentSelector<RealVector>(dominateOnEqualities: false);
        var grid = ExperimentTestSupport.CreateGeneticAlgorithm().AsParameterGrid()
            .VaryBy<IOperator<Selection, RealVector>>("Selector", [pareto])
            .VaryBy("Selector.TournamentSize", [4]);

        var (algorithm, settings) = Experiment.Create(grid).Decode(0);

        algorithm.Selector.ShouldBe(pareto with { TournamentSize = 4 });
        settings[1].ShouldBe(new ParameterValue("Selector.TournamentSize", ParetoCrowdingTournamentSelector<RealVector>.TournamentSizeParameter, CountOrFraction.FromCount(4)));
        grid.Dimensions[1].Parameter.ShouldBeSameAs(TournamentSelector<RealVector>.TournamentSizeParameter);
    }

    [Fact]
    public void ANameAfterADescriptorFollowsTheConfigurationAnEarlierDimensionPlaced()
    {
        var gaussian = new GaussianMutator(positions: 0.2, mutationStrength: 0.15);
        var polynomial = new PolynomialMutator();
        var grid = (ExperimentTestSupport.CreateGeneticAlgorithm() with { Mutator = gaussian }).AsParameterGrid()
            .VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter, [gaussian, polynomial])
            .VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then("Positions"), [0.4]);

        var experiment = Experiment.Create(grid);

        experiment.Decode(0).Algorithm.Mutator.ShouldBe(gaussian with { Positions = 0.4 });
        experiment.Decode(1).Algorithm.Mutator.ShouldBe(polynomial with { Positions = 0.4 });
    }

    [Fact]
    public void EquivalentListIndicesLabelOneSetting()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();
        var grid = CycleAlgorithm.Create(ga, ga with { PopulationSize = 30 }).AsParameterGrid()
            .VaryBy("Algorithms[00].PopulationSize", [10])
            .VaryBy("Algorithms[0].PopulationSize", [20]);

        var (_, settings) = Experiment.Create(grid).Decode(0);

        settings.AsEnumerable().ShouldBe([new ParameterValue("Algorithms[0].PopulationSize", GeneticAlgorithm<RealVector>.PopulationSizeParameter, 20)]);
        grid.Dimensions.Select(dimension => dimension.Path).ShouldBe(["Algorithms[0].PopulationSize", "Algorithms[0].PopulationSize"]);
    }

    [Fact]
    public void APathOfOneDescriptorAddsTheSameDimensionAsTheDescriptor()
    {
        var algorithm = ExperimentTestSupport.CreateGeneticAlgorithm();
        ParameterPath<GeneticAlgorithm<RealVector>, int> size = GeneticAlgorithm<RealVector>.PopulationSizeParameter;

        algorithm.AsParameterGrid().VaryBy(size, [10, 20]).ShouldBe(algorithm.AsParameterGrid().VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, [10, 20]));
    }

    // A descriptor of the same name is still another parameter.
    [Fact]
    public void DescriptorVariationRejectsADescriptorThePrototypeDoesNotDeclare()
    {
        var undeclared = new Parameter<GeneticAlgorithm<RealVector>, int>("PopulationSize", static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

        Should.Throw<ArgumentException>(() => ExperimentTestSupport.CreateGeneticAlgorithm().AsParameterGrid().VaryBy(undeclared, [10]))
            .Message.ShouldContain("does not declare");
    }

    [Fact]
    public void CycleAlgorithmListsCanBeVariedByDescriptorAndName()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();
        var es = new EvolutionStrategy<RealVector> { Creator = ga.Creator, Mutator = ga.Mutator };
        var cycle = CycleAlgorithm.Create(ga, es);
        var parameter = CycleAlgorithm<RealVector, PopulationState<RealVector>>.AlgorithmsParameter;
        var byDescriptor = cycle.AsParameterGrid().VaryBy(CycleAlgorithm<RealVector, PopulationState<RealVector>>.AlgorithmsParameter, [[ga, es], [ga]]);
        var byName = cycle.AsParameterGrid().VaryBy<ValueArray<IAlgorithm<RealVector, PopulationState<RealVector>>>>("Algorithms", [[ga, es], [ga]]);
        var problem = new TestFunctionProblem(new RastriginFunction(2));

        var run = Experiment.Create([byDescriptor, byName]).CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.Trials.Select(trial => trial.Algorithm.Algorithms.Count).ShouldBe([2, 1, 2, 1]);
        foreach (var trial in run.Trials)
        {
            var (_, descriptor, value) = trial.Settings.Single();
            descriptor.ShouldBeSameAs(parameter);
            value.ShouldBeOfType<ValueArray<IAlgorithm<RealVector, PopulationState<RealVector>>>>().ShouldBe(trial.Algorithm.Algorithms);
        }
    }

    [Fact]
    public void NameVariationAcceptsUnderlyingValuesAndNullForNullableParameters()
    {
        var cycle = CycleAlgorithm.Create(new ProbeAlgorithm(0));
        var integers = cycle.AsParameterGrid().VaryBy("MaximumCycles", [2]);
        var includesNull = cycle.AsParameterGrid().VaryBy<int?>("MaximumCycles", [null, 3]);

        var run = ExperimentTestSupport.CreateRun(Experiment.Create([integers, includesNull]));

        run.Trials.Select(trial => trial.Algorithm.MaximumCycles).ShouldBe([2, null, 3]);
    }

    [Fact]
    public void NameVariationConvertsNumbersToTheDeclaredType()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();
        var rates = ga.AsParameterGrid().VaryBy("MutationRate", [0, 1]);
        var counts = ga.AsParameterGrid().VaryBy("Mutator.Positions", [1, 2]);
        var fractions = ga.AsParameterGrid().VaryBy("Mutator.Positions", [0.5, 1.0]);

        var run = Experiment.Create([rates, counts, fractions]).CreateRun(new TestFunctionProblem(new SphereFunction(2)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.Trials.Select(trial => trial.Settings.Single().Value).ShouldBe(
            [0.0, 1.0, CountOrFraction.FromCount(1), CountOrFraction.FromCount(2), CountOrFraction.FromFraction(0.5), CountOrFraction.FromFraction(1.0)]);
    }

    // The descriptor fixes the list's element type, so each number keeps its own meaning.
    [Fact]
    public void DescriptorVariationMixesCountsAndFractions()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();

        var grid = ga.AsParameterGrid().VaryBy(GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.PositionsParameter), [1, 0.5]);

        grid.Dimensions.Single().Values.ShouldBe([CountOrFraction.FromCount(1), CountOrFraction.FromFraction(0.5)]);
    }

    [Fact]
    public void ACountAndAShareOfElites_AreDifferentSettings()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();
        var byDescriptor = ga.AsParameterGrid().VaryBy(GeneticAlgorithm<RealVector>.ElitesParameter, [1, 1.0]);
        var countsByName = ga.AsParameterGrid().VaryBy("Elites", [1]);
        var sharesByName = ga.AsParameterGrid().VaryBy("Elites", [1.0]);

        var run = Experiment.Create([byDescriptor, countsByName, sharesByName]).CreateRun(new TestFunctionProblem(new SphereFunction(2)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        CountOrFraction[] expected = [CountOrFraction.FromCount(1), CountOrFraction.FromFraction(1.0), CountOrFraction.FromCount(1), CountOrFraction.FromFraction(1.0)];
        run.Trials.Select(trial => trial.Algorithm.Elites).ShouldBe(expected);
        run.Trials.Select(trial => trial.Settings.Single().Value).ShouldBe(expected.Cast<object?>());
    }

    [Fact]
    public void ATournamentSizeKeepsCountsAndSharesDistinct()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();
        var counts = ga.AsParameterGrid().VaryBy("Selector.TournamentSize", [1]);
        var shares = ga.AsParameterGrid().VaryBy("Selector.TournamentSize", [1.0]);

        var experiment = Experiment.Create([counts, shares]);

        experiment.Decode(0).Algorithm.Selector.ShouldBe(new TournamentSelector<RealVector>(CountOrFraction.FromCount(1)));
        experiment.Decode(1).Algorithm.Selector.ShouldBe(new TournamentSelector<RealVector>(CountOrFraction.FromFraction(1.0)));
    }

    // Five percent of 50, 100 and 200 are 2.5, 5 and 10 elites.
    [Fact]
    public void AShareOfElites_ScalesWithThePopulationSizesOfAGrid()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();
        var shares = ga.AsParameterGrid().VaryBy("PopulationSize", [50, 100, 200]).VaryBy("Elites", [0.05]);

        var populations = FinalPopulations(shares);

        populations.ShouldBe(FinalPopulations(Counted(50, 3), Counted(100, 5), Counted(200, 10)));
        populations[0].ShouldNotBe(FinalPopulations(Counted(50, 2))[0]);

        ParameterGrid<RealVector, GeneticAlgorithm<RealVector>, PopulationState<RealVector>> Counted(int populationSize, int elites)
        {
            return (ga with { PopulationSize = populationSize, Elites = elites }).AsParameterGrid();
        }

        static Population<RealVector>[] FinalPopulations(params ParameterGrid<RealVector, GeneticAlgorithm<RealVector>, PopulationState<RealVector>>[] grids)
        {
            var results = Experiment.Create([.. grids]).RunToCompletion(new TestFunctionProblem(new SphereFunction(2)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
            return [.. results.Select(result => result.State.Population)];
        }
    }

    [Fact]
    public void NameVariationRejectsUnknownAmbiguousAndIncompatibleParametersImmediately()
    {
        var ga = ExperimentTestSupport.CreateGeneticAlgorithm();
        var grid = ga.AsParameterGrid();
        var ambiguous = new DuplicateParameterAlgorithm { Creator = ga.Creator, Crossover = ga.Crossover, Mutator = ga.Mutator };
        Should.Throw<ArgumentException>(() => grid.VaryBy("Selector.Size", [2])).Message.ShouldContain("Selector.Size");
        Should.Throw<ArgumentException>(() => grid.VaryBy("PopulationSize", [0.1])).Message.ShouldContain("'PopulationSize' is declared as Int32 and cannot hold the Double 0.1");
        Should.Throw<ArgumentException>(() => ambiguous.AsParameterGrid().VaryBy("PopulationSize", [2])).Message.ShouldContain("declares 2 parameters named PopulationSize");
    }

    private sealed record DuplicateParameterAlgorithm : GeneticAlgorithm<RealVector>
    {
        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), PopulationSizeParameter];
    }

    [Fact]
    public void EqualConfigurationsHaveDistinctParameterCandidateIndexesAndRuns()
    {
        var grid = new AdditiveStepAlgorithm(0).AsParameterGrid()
            .VaryBy([1, 1], (algorithm, increment) => algorithm with { Increment = increment });

        var trials = ExperimentTestSupport.CreateRun(Experiment.Create(grid)).Trials;

        trials.Select(trial => (trial.ParameterCandidateIndex, trial.Repetition)).ShouldBe([(0, 0), (1, 0)]);
        trials[0].Algorithm.ShouldBe(trials[1].Algorithm);
        trials[0].Run.ShouldNotBeSameAs(trials[1].Run);
    }

    [Fact]
    public void ExperimentSnapshotsInputsAndDecodesAtRunCreation()
    {
        var increments = new List<int> { 1, 2 };
        var calls = 0;
        var grid = new AdditiveStepAlgorithm(0).AsParameterGrid()
            .VaryBy(increments, (algorithm, increment) =>
            {
                calls++;
                return algorithm with { Increment = increment };
            });
        var grids = new[] { grid, new AdditiveStepAlgorithm(3).AsParameterGrid() };
        var experiment = Experiment.Create(grids, repetitions: 2);

        increments[0] = 10;
        grids[1] = new AdditiveStepAlgorithm(30).AsParameterGrid();
        calls.ShouldBe(0);

        var trials = ExperimentTestSupport.CreateRun(experiment).Trials;
        calls.ShouldBe(2);
        trials.Select(trial => (trial.Algorithm.Increment, trial.Repetition))
            .ShouldBe([(1, 0), (1, 1), (2, 0), (2, 1), (3, 0), (3, 1)]);
    }

    [Fact]
    public void EmptyDimensionsGridListsAndProblemListsAreRejectedImmediately()
    {
        var grid = ExperimentTestSupport.CreateGeneticAlgorithm().AsParameterGrid();
        Should.Throw<ArgumentException>(() => grid.VaryBy<int>([], (algorithm, size) => algorithm with { PopulationSize = size }))
            .Message.ShouldContain("lambda dimension");
        Should.Throw<ArgumentException>(() => grid.VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, []))
            .Message.ShouldContain("PopulationSize");
        Should.Throw<ArgumentException>(() => grid.VaryBy<int>("PopulationSize", [])).Message.ShouldContain("PopulationSize");
        Should.Throw<ArgumentException>(() => Experiment.Create<int, ProbeAlgorithm, PopulationState<int>>([])).ParamName.ShouldBe("grids");
        var failure = Should.Throw<ArgumentException>(() => Experiment.Create(grid).CreateRun(Array.Empty<TestFunctionProblem>(), RandomNumberGenerator.Create(42)));
        failure.ParamName.ShouldBe("problems");
        failure.Message.ShouldStartWith("Supply at least one problem.");
    }

    [Fact]
    public void UntypedWriteRejectsAnIncompatibleValue()
    {
        var algorithm = ExperimentTestSupport.CreateGeneticAlgorithm();
        IParameter parameter = GeneticAlgorithm<RealVector>.PopulationSizeParameter;

        var failure = Should.Throw<ArgumentException>(() => parameter.WithValue(algorithm, 20L));

        failure.ParamName.ShouldBe("value");
        failure.Message.ShouldContain("PopulationSize");
    }

    [Fact]
    public void DecodingFailureReportsGlobalParameterCandidateIndexAndOriginalException()
    {
        var prototype = new ProbeAlgorithm(0);
        var failure = new InvalidOperationException("Broken configurator");
        var grid = prototype.AsParameterGrid().VaryBy([10, 20], (algorithm, value) => value == 20 ? throw failure : algorithm with { Value = value });
        var experiment = Experiment.Create([prototype.AsParameterGrid(), grid]);

        var exception = Should.Throw<InvalidOperationException>(() => ExperimentTestSupport.CreateRun(experiment));
        exception.Message.ShouldContain("parameter candidate 2");
        exception.InnerException.ShouldBeSameAs(failure);
        var indexedException = Should.Throw<InvalidOperationException>(() => experiment.Decode(2));
        indexedException.Message.ShouldBe(exception.Message);
        indexedException.InnerException.ShouldBeSameAs(failure);
    }

    [Fact]
    public void ProblemsAndParameterCandidatesDetermineTheStartingStreams()
    {
        var prototype = new ProbeAlgorithm(0);
        var experiment = Experiment.Create([prototype.AsParameterGrid(), (prototype with { Value = 1 }).AsParameterGrid()], repetitions: 2);
        var first = FuncProblem.Create((int value) => value, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var second = FuncProblem.Create((int value) => -value, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

        var shared = experiment.CreateRun([first, second], RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var independent = experiment with { ShareRandomStreamsAcrossParameterCandidates = false };
        var independentRun = independent.CreateRun([first, second], RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        shared.Trials.Select(trial => (trial.ProblemPosition, trial.ParameterCandidateIndex, trial.Repetition)).ShouldBe([
            (0, 0, 0), (0, 0, 1), (0, 1, 0), (0, 1, 1), (1, 0, 0), (1, 0, 1), (1, 1, 0), (1, 1, 1)
        ]);
        FuncProblem<int, DummySearchSpace<int>> concreteProblem = shared.Trials[0].Problem;
        concreteProblem.ShouldBeSameAs(first);
        shared.Trials[4].Problem.ShouldBeSameAs(second);
        shared.Trials.Select(trial => trial.Run.Random).Distinct(ReferenceEqualityComparer.Instance).Count().ShouldBe(8);

        var draws = shared.Trials.Select(trial => trial.Run.Random.Fork(0).NextInt(int.MaxValue)).ToArray();
        draws[..2].ShouldBe(draws[2..4]);
        draws[4..6].ShouldBe(draws[6..8]);
        new[] { draws[0], draws[1], draws[4], draws[5] }.Distinct().Count().ShouldBe(4);
        independentRun.Trials.Select(trial => trial.Run.Random).Distinct(ReferenceEqualityComparer.Instance).Count().ShouldBe(8);
        independentRun.Trials.Select(trial => trial.Run.Random.Fork(0).NextInt(int.MaxValue)).Distinct().Count().ShouldBe(8);
    }

    [Fact]
    public void InterfaceProblemListKeepsDifferentProblemInstances()
    {
        var first = new TestFunctionProblem(new RastriginFunction(2));
        var second = FuncProblem.Create((RealVector value) => value[0], first.SearchSpace, SingleObjective.Minimize);
        IReadOnlyList<IProblem<RealVector, BoundedRealVectorSearchSpace>> problems = [first, second];

        var grid = ExperimentTestSupport.CreateGeneticAlgorithm().AsParameterGrid();
        var run = Experiment.Create(grid).CreateRun(problems, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.Trials[0].Problem.ShouldBeSameAs(first);
        run.Trials[1].Problem.ShouldBeSameAs(second);
        run.Trials.Select(trial => trial.ProblemPosition).ShouldBe([0, 1]);
    }
}
