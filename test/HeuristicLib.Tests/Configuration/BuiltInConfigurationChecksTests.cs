using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using NormalIntegerCreator = HEAL.HeuristicLib.IntegerVectors.NormalDistributedCreator;
using NormalRealCreator = HEAL.HeuristicLib.RealVectors.NormalDistributedCreator;
using UniformRealCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Configuration;

// The settings each built-in configuration rejects. Every rejected value stands next to its accepted neighbor.
public class BuiltInConfigurationChecksTests
{
    private static readonly BoundedRealVectorSearchSpace RealSpace = new(2, -1, 1);
    private static readonly BoundedRealVectorSearchSpace HalfBoundedSpace = new(2, -1, double.PositiveInfinity);
    private static readonly IntegerVectorSearchSpace IntegerSpace = new(2, -1, 1);

    // Addition is the only operation, so a full tree of depth 3 has 7 nodes.
    private static readonly ExpressionTreeSearchSpace TreeSpace = new(maximumLength: 6, maximumDepth: 4, symbols: [Symbols.Addition, Symbols.Variable(["x"]), Symbols.Parameter()]);
    private static readonly ExpressionTreeSearchSpace FixedConstantSpace = new(maximumLength: 6, maximumDepth: 4, symbols: [Symbols.Addition, Symbols.Variable(["x"])]);
    private static readonly ExpressionTreeSearchSpace SingleNodeSpace = new(maximumLength: 1, maximumDepth: 1, symbols: [Symbols.Addition, Symbols.Variable(["x"])]);

    private static readonly IOperator<Evaluation, RealVector> Evaluator = new ProblemEvaluator<RealVector>();
    private static readonly IOperator<Mutation, RealVector> Mutator = new NoChangeOperator<Mutation, RealVector>();
    private static readonly IOperator<Selection, RealVector> Selector = new RandomSelector<RealVector>();

    private static readonly GeneticAlgorithm<RealVector> Genetic = new()
    {
        Creator = new UniformRealCreator(),
        Crossover = SelectFirstParentCrossover<RealVector>.Instance,
        Mutator = Mutator,
        Selector = Selector,
        Elites = 0
    };

    private static readonly OffspringSelectionGeneticAlgorithm<RealVector> OffspringSelection = new() { Creator = new UniformRealCreator(), Crossover = SelectFirstParentCrossover<RealVector>.Instance, Mutator = Mutator };
    private static readonly NSGA2<RealVector> Nsga = new() { Creator = new UniformRealCreator(), Crossover = SelectFirstParentCrossover<RealVector>.Instance, Mutator = Mutator };
    private static readonly EvolutionStrategy<RealVector> Strategy = new() { Creator = new UniformRealCreator(), Mutator = Mutator, Selector = Selector };
    private static readonly CMAEvolutionStrategy Cma = new() { Creator = new NormalRealCreator(0.0, 1.0) };
    private static readonly ParticleSwarmOptimization Swarm = new() { Creator = new UniformRealCreator() };
    private static readonly HillClimber<RealVector> Climber = new() { Creator = new UniformRealCreator(), Mutator = Mutator };

    // Name, rejected configuration, parameter it is reported for and accepted neighbor.
    private static readonly Dictionary<string, (Func<ValidationReport> Rejected, string Path, Func<ValidationReport> Accepted)> Settings = new()
    {
        ["GA population"] = Over(Genetic with { PopulationSize = 0 }, "PopulationSize", Genetic with { PopulationSize = 1 }),
        ["GA offspring"] = Over(Genetic with { Elites = 1.0, NumberOfOffspring = 0 }, "NumberOfOffspring", Genetic with { Elites = 1.0, NumberOfOffspring = 1 }),
        ["GA offspring that leave a place empty"] = Over(Genetic with { Elites = 1, NumberOfOffspring = 98 }, "NumberOfOffspring", Genetic with { Elites = 1, NumberOfOffspring = 99 }),
        ["GA undefined share of offspring"] = Over(Genetic with { NumberOfOffspring = double.NaN }, "NumberOfOffspring", Genetic with { NumberOfOffspring = 1.0 }),
        ["GA infinite share of offspring"] = Over(Genetic with { NumberOfOffspring = double.PositiveInfinity }, "NumberOfOffspring", Genetic with { NumberOfOffspring = double.MaxValue }),
        ["Offspring selection population"] = Over(OffspringSelection with { PopulationSize = 0 }, "PopulationSize", OffspringSelection with { PopulationSize = 1 }),
        ["Offspring selection ramp"] = Over(OffspringSelection with { ComparisonFactor = new LinearComparisonFactor(0, 1), MaximumGenerations = null }, "ComparisonFactor", OffspringSelection with { ComparisonFactor = new LinearComparisonFactor(0, 1), MaximumGenerations = 1 }),
        ["Offspring selection custom schedule"] = Over(OffspringSelection with { ComparisonFactor = new HalfwayFactor(), MaximumGenerations = null }, "ComparisonFactor", OffspringSelection with { ComparisonFactor = new HalfwayFactor() }),
        ["NSGA-II population"] = Over(Nsga with { PopulationSize = 0 }, "PopulationSize", Nsga with { PopulationSize = 1 }),
        ["ES population"] = Over(Strategy with { PopulationSize = 0 }, "PopulationSize", Strategy with { PopulationSize = 1 }),
        ["ES offspring"] = Over(Strategy with { NumberOfOffspring = 0 }, "NumberOfOffspring", Strategy with { NumberOfOffspring = 1 }),
        ["ES without a share of offspring"] = Over(Strategy with { NumberOfOffspring = 0.0 }, "NumberOfOffspring", Strategy with { NumberOfOffspring = Boundaries.JustAboveZero }),
        ["ES undefined share of offspring"] = Over(Strategy with { NumberOfOffspring = double.NaN }, "NumberOfOffspring", Strategy with { NumberOfOffspring = 1.0 }),
        ["ES infinite share of offspring"] = Over(Strategy with { NumberOfOffspring = double.PositiveInfinity }, "NumberOfOffspring", Strategy with { NumberOfOffspring = double.MaxValue }),
        ["Tournament of an infinite share"] = Over(new TournamentSelector<RealVector>(double.PositiveInfinity), "TournamentSize", new TournamentSelector<RealVector>(double.MaxValue)),
        ["Crowding tournament of an infinite share"] = Over(new ParetoCrowdingTournamentSelector<RealVector>(false) { TournamentSize = double.PositiveInfinity }, "TournamentSize", new ParetoCrowdingTournamentSelector<RealVector>(false) { TournamentSize = double.MaxValue }),
        ["CMA-ES population"] = Over(Cma with { PopulationSize = 1 }, "PopulationSize", Cma with { PopulationSize = 2 }),
        ["CMA-ES step size of zero"] = Over(Cma with { InitialStepSizes = 0.0 }, "InitialStepSizes", Cma with { InitialStepSizes = double.Epsilon }),
        ["CMA-ES infinite step size"] = Over(Cma with { InitialStepSizes = double.PositiveInfinity }, "InitialStepSizes", Cma with { InitialStepSizes = double.MaxValue }),
        ["CMA-ES undefined step size"] = Over(Cma with { InitialStepSizes = new RealVector(1, double.NaN) }, "InitialStepSizes", Cma with { InitialStepSizes = new RealVector(1, -1) }),
        ["CMA-ES number of step sizes"] = Over(Cma with { InitialStepSizes = new RealVector(1, 1, 1) }, "InitialStepSizes", Cma with { InitialStepSizes = new RealVector(1, 1) }),
        ["CMA-ES step size without two bounds"] = Over(Cma, "InitialStepSizes", Cma with { InitialStepSizes = 1.0 }, HalfBoundedSpace),
        ["Particle swarm size"] = Over(Swarm with { SwarmSize = 0 }, "SwarmSize", Swarm with { SwarmSize = 1 }),
        ["Particle swarm inertia"] = Over(
            Swarm with { Inertia = double.PositiveInfinity }, "Inertia", Swarm with { Inertia = double.MaxValue }),
        ["Particle swarm personal attraction"] = Over(
            Swarm with { PersonalAttraction = double.NaN }, "PersonalAttraction", Swarm with { PersonalAttraction = -1 }),
        ["Particle swarm social attraction"] = Over(
            Swarm with { SocialAttraction = double.NegativeInfinity }, "SocialAttraction",
            Swarm with { SocialAttraction = double.MinValue }),
        ["Cycle stages"] = Over(new CycleAlgorithm<RealVector, PopulationState<RealVector>>([]), "Algorithms", CycleAlgorithm.Create(Genetic)),
        ["Pipeline stages"] = Over(new PipelineAlgorithm<RealVector, PopulationState<RealVector>>([]), "Algorithms", PipelineAlgorithm.Create(Genetic)),
        ["Shared configurations"] =
            Over(new SharingAlgorithm<RealVector, PopulationState<RealVector>>(Genetic, []), "Shared", Genetic.Sharing(Mutator)),
        ["Repetitions"] = Over(Evaluator.AsRepeated(0), "Repetitions", Evaluator.AsRepeated(1)),
        ["Choice per call without children"] = Over(new ChoosePerInvocationOperator<Mutation, RealVector>([]), "ChildOperators", new ChoosePerInvocationOperator<Mutation, RealVector>([Mutator])),
        ["Choice per item without children"] = Over(new ChoosePerItemOperator<Mutation, RealVector>([]), "ChildOperators", new ChoosePerItemOperator<Mutation, RealVector>([Mutator])),
        ["Choice per call weights"] = Over(ChoosePerInvocationOperator.Create([Mutator, Mutator], [1.0]), "Weights", ChoosePerInvocationOperator.Create([Mutator, Mutator], [1.0, 1.0])),
        ["Choice per item weights"] = Over(ChoosePerItemOperator.Create([Mutator, Mutator], [1.0]), "Weights", ChoosePerItemOperator.Create([Mutator, Mutator], [1.0, 1.0])),
        ["Uniform creator minimum"] = Over(new UniformRealCreator { Minimum = Math.BitDecrement(-1.0) }, "Minimum", new UniformRealCreator { Minimum = -1.0 }),
        ["Uniform creator maximum"] = Over(new UniformRealCreator { Maximum = Math.BitIncrement(1.0) }, "Maximum", new UniformRealCreator { Maximum = 1.0 }),
        ["Uniform creator order"] = Over(new UniformRealCreator { Minimum = 0.5, Maximum = 0.25 }, "", new UniformRealCreator { Minimum = 0.25, Maximum = 0.5 }),
        ["Normal creator means"] = Over(new NormalRealCreator(new RealVector(0, 0, 0), 1.0), "Means", new NormalRealCreator(new RealVector(0, 0), 1.0)),
        ["Normal creator sigmas"] = Over(new NormalRealCreator(0.0, new RealVector(1, 1, 1)), "Sigmas", new NormalRealCreator(0.0, new RealVector(1, 1))),
        ["Integer normal creator means"] = Over(new NormalIntegerCreator(new RealVector(0, 0, 0), 1.0), "Means", new NormalIntegerCreator(new RealVector(0, 0), 1.0), IntegerSpace),
        ["Integer normal creator sigmas"] = Over(new NormalIntegerCreator(0.0, new RealVector(1, 1, 1)), "Sigmas", new NormalIntegerCreator(0.0, new RealVector(1, 1)), IntegerSpace),
        ["Rounded normal sigma"] = Over(new RoundedNormalMutator { Sigma = new RealVector(1, 1, 1) }, "Sigma", new RoundedNormalMutator { Sigma = new RealVector(1, 1) }, IntegerSpace),
        ["Full depth"] = Over(new FullTreeCreator { Depth = 0 }, "Depth", new FullTreeCreator { Depth = 1 }, TreeSpace),
        ["Full depth over the length limit"] = Over(new FullTreeCreator { Depth = 3 }, "Depth", new FullTreeCreator { Depth = 2 }, TreeSpace),
        ["Grow depth"] = Over(new GrowTreeCreator { MaximumDepth = 0 }, "MaximumDepth", new GrowTreeCreator { MaximumDepth = 1 }, TreeSpace),
        ["Grow depth over the depth limit"] = Over(new GrowTreeCreator { MaximumDepth = 5 }, "MaximumDepth", new GrowTreeCreator { MaximumDepth = 4 }, TreeSpace),
        ["Ramped minimum"] = Over(new RampedHalfAndHalfTreeCreator { MinimumDepth = 0 }, "MinimumDepth", new RampedHalfAndHalfTreeCreator { MinimumDepth = 1 }, TreeSpace),
        ["Ramped maximum"] = Over(new RampedHalfAndHalfTreeCreator { MinimumDepth = 1, MaximumDepth = 0 }, "MaximumDepth", new RampedHalfAndHalfTreeCreator { MinimumDepth = 1, MaximumDepth = 1 }, TreeSpace),
        ["Ramped maximum below the minimum"] = Over(new RampedHalfAndHalfTreeCreator { MinimumDepth = 2, MaximumDepth = 1 }, "MaximumDepth", new RampedHalfAndHalfTreeCreator { MinimumDepth = 2, MaximumDepth = 2 }, TreeSpace),
        ["Ramped maximum over the length limit"] = Over(new RampedHalfAndHalfTreeCreator { MaximumDepth = 3 }, "MaximumDepth", new RampedHalfAndHalfTreeCreator { MaximumDepth = 2 }, TreeSpace),
        ["Ramped minimum over the length limit"] = Over(new RampedHalfAndHalfTreeCreator { MinimumDepth = 3 }, "MinimumDepth", new RampedHalfAndHalfTreeCreator(), TreeSpace),
        ["Ramped minimum over single nodes"] = Over(new RampedHalfAndHalfTreeCreator { MinimumDepth = 3 }, "MinimumDepth", new RampedHalfAndHalfTreeCreator(), SingleNodeSpace),
        ["Fitting iterations"] = Over(new NumericParameterFittingRefiner { MaximumIterations = -1 }, "MaximumIterations", new NumericParameterFittingRefiner { MaximumIterations = 0 }, TreeSpace),
        ["Fitting rows"] = Over(new NumericParameterFittingRefiner { FittingData = Data("x", []) }, "FittingData", new NumericParameterFittingRefiner { FittingData = Data("x", [1.0]) }, TreeSpace),
        ["Fitting variables"] = Over(new NumericParameterFittingRefiner { FittingData = Data("other", [1.0]) }, "FittingData", new NumericParameterFittingRefiner { FittingData = Data("x", [1.0]) }, TreeSpace)
    };

    // The path reported for a configuration that ranks objective vectors by a total order, or null for one that does not.
    // Where a setting decides it, the path names the setting, and both sides are listed.
    private static readonly Dictionary<string, (IConfigurationNode Configuration, string? Path)> TotalOrder = new()
    {
        ["GA without elites"] = (Genetic with { Elites = 0 }, null),
        ["GA without elites and with an offspring for every place"] = (Genetic with { Elites = 0, NumberOfOffspring = 1.0 }, null),
        ["GA without elites and with more offspring than places"] = (Genetic with { Elites = 0, NumberOfOffspring = 101 }, "NumberOfOffspring"),
        ["GA with an elite"] = (Genetic with { Elites = 1 }, "Elites"),
        ["GA with a share of elites"] = (Genetic with { Elites = Boundaries.JustAboveZero }, "Elites"),
        ["GA with an empty share of elites"] = (Genetic with { Elites = 0.0 }, null),
        ["GA with an undefined share of elites"] = (Genetic with { Elites = double.NaN }, null),
        ["NSGA-II"] = (Nsga, null),
        ["G-SEMO"] = (new GSEMO<RealVector> { Creator = new UniformRealCreator(), Mutator = Mutator }, null),
        ["Comma strategy"] = (Strategy with { Strategy = EvolutionStrategyType.Comma }, ""),
        ["Plus strategy"] = (Strategy with { Strategy = EvolutionStrategyType.Plus }, ""),
        ["CMA-ES"] = (Cma, ""),
        ["Particle swarm"] = (Swarm, ""),
        ["Hill climber"] = (Climber, null),
        ["Random search"] = (new RandomSearch<RealVector> { Creator = new UniformRealCreator() }, null),
        ["Tournament of two"] = (new TournamentSelector<RealVector>(2), null),
        ["Tournament of an undefined share"] = (new TournamentSelector<RealVector>(double.NaN), null),
        ["Elite selector without elites"] = (Selector.CombinedWithElites(0), null),
        ["Elite selector with an elite"] = (Selector.CombinedWithElites(1), "Elites"),
        ["Elite selector with a share of elites"] = (Selector.CombinedWithElites(Boundaries.JustAboveZero), "Elites"),
        ["Elite selector with an empty share of elites"] = (Selector.CombinedWithElites(0.0), null),
        ["Elitism replacer without elites"] = (new ElitismReplacer<RealVector>(0), null),
        ["Elitism replacer with an elite"] = (new ElitismReplacer<RealVector>(1), "Elites"),
        ["Elitism replacer with a share of elites"] = (new ElitismReplacer<RealVector>(Boundaries.JustAboveZero), "Elites"),
        ["Elitism replacer with an empty share of elites"] = (new ElitismReplacer<RealVector>(0.0), null),
        ["Random selector"] = (Selector, null),
        ["Best selector"] = (new BestSelector<RealVector>(), ""),
        ["Worst selector"] = (new WorstSelector<RealVector>(), ""),
        ["Linear rank selector"] = (new LinearRankSelector<RealVector>(), ""),
        ["Generalized rank selector"] = (new GeneralizedRankSelector<RealVector>(1), ""),
        ["Comma replacer"] = (new CommaSelectionReplacer<RealVector>(), ""),
        ["Plus replacer"] = (new PlusSelectionReplacer<RealVector>(), ""),
        ["Stagnation after nothing"] = (new StagnationTerminator<RealVector> { StagnationThreshold = 0 }, null),
        ["Stagnation after one state"] = (new StagnationTerminator<RealVector> { StagnationThreshold = 1 }, "StagnationThreshold"),
        ["Repeated mean"] = (Evaluator.AsRepeated(2), null),
        ["Repeated median"] = (Evaluator.AsRepeated(2, ObjectiveVectorAggregation.Median), "Aggregator"),
        ["Repeated best"] = (Evaluator.AsRepeated(2, ObjectiveVectorAggregation.Best), "Aggregator"),
        ["Repeated worst"] = (Evaluator.AsRepeated(2, ObjectiveVectorAggregation.Worst), "Aggregator"),
        ["Repeated with a custom ranking"] = (Evaluator.AsRepeated(2, new FirstRankedAggregator()), "Aggregator")
    };

    public static TheoryData<string> SettingNames => [.. Settings.Keys];
    public static TheoryData<string> TotalOrderNames => [.. TotalOrder.Keys];

    [Theory]
    [MemberData(nameof(SettingNames))]
    public void ASettingTheConfigurationCannotRunWith_IsReportedForItsParameter(string name)
    {
        var (rejected, path, accepted) = Settings[name];

        rejected().Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe([path]);
        accepted().Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(TotalOrderNames))]
    public void AConfigurationThatComparesByATotalOrder_IsReportedForAnObjectiveWithoutOne(string name)
    {
        var (configuration, path) = TotalOrder[name];

        Validate(configuration, MultiObjective.Minimize(2)).Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(path is null ? [] : [path]);
        Validate(configuration, MultiObjective.WeightedSum([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], null)).Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void EverySettingOfTheGeneticAlgorithmThatNeedsAChange_IsReportedOnce()
    {
        var objectives = MultiObjective.Minimize(2);

        Validate(Genetic with { PopulationSize = 0, NumberOfOffspring = 0 }, SingleObjective.Minimize).Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(["PopulationSize", "NumberOfOffspring"]);
        Validate(Genetic with { Elites = 1, NumberOfOffspring = 101 }, objectives).Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(["Elites", "NumberOfOffspring"]);
        Validate(Genetic with { Elites = 0, NumberOfOffspring = double.PositiveInfinity }, objectives).Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(["NumberOfOffspring"]);
    }

    [Fact]
    public void ASettingThatNeedsATotalOrder_IsReportedWithItsValue()
    {
        Validate(Genetic with { Elites = 2 }, MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldBe("must not require a total order of objective vectors, which the problem's objective does not define (use an objective with one, such as MultiObjective.WeightedSum, or an algorithm that works without one, such as NSGA2), but is 2");
        Validate(Genetic with { Elites = 1.0 }, MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem().Message.ShouldEndWith(", but is 1.0");
    }

    [Fact]
    public void AConfigurationForOneObjectiveOrATotalOrder_IsReportedWithWhatToUseInstead()
    {
        Validate(new LinearRankSelector<RealVector>(), MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldEndWith("compares objective vectors by a total order, which the problem's objective does not define. Use an objective with one, such as MultiObjective.WeightedSum, or an algorithm that works without one, such as NSGA2");
        // A weighted total order does not help here, because the problem still has two objectives.
        Validate(new ProportionalSelector<RealVector>(), MultiObjective.WeightedSum([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], null)).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldEndWith("needs a single-objective problem. Use an algorithm for several objectives, such as NSGA2, or a problem that returns their weighted sum as its only objective value");
    }

    [Fact]
    public void ASettingPerObjective_MustMatchTheNumberOfObjectives()
    {
        Validate(new TargetTerminator<RealVector>(1.0), MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Target");
        Validate(new TargetTerminator<RealVector>(1.0), SingleObjective.Minimize).Diagnostics.ShouldBeEmpty();
        Validate(Evaluator.ScaledToBestKnown(1.0), MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("BestKnown");
        Validate(Evaluator.ScaledToBestKnown(1.0), SingleObjective.Minimize).Diagnostics.ShouldBeEmpty();
        Validate(Evaluator.LimitEvaluations(1, 1.0), MultiObjective.Minimize(2))
            .Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("FallbackObjectiveVector");
        Validate(Evaluator.LimitEvaluations(1, 1.0), SingleObjective.Minimize).Diagnostics.ShouldBeEmpty();
        Validate(Evaluator.LimitEvaluations(1), MultiObjective.Minimize(2)).Diagnostics.ShouldBeEmpty();
    }

    // Building a configuration without validating the whole graph first applies the same check.
    [Fact]
    public void ATargetOfAnotherLength_IsRejectedWhenTheTerminatorIsBuilt()
    {
        var problem = FuncProblem.Create(static (RealVector vector) => vector[0], RealSpace, MultiObjective.Minimize(2));
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<RealVector, BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>, PopulationState<RealVector>>(problem);

        Should.Throw<InvalidOperationException>(() => scope.Resolve(new TargetTerminator<RealVector>(1.0))).Message.ShouldContain("Target");
    }

    [Fact]
    public void ProportionalSelection_NeedsASingleObjective()
    {
        Validate(new ProportionalSelector<RealVector>(), MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("single-objective");
        Validate(new ProportionalSelector<RealVector>(), SingleObjective.Minimize).Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void OffspringSelection_NeedsASingleObjective()
    {
        Validate(OffspringSelection, MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("single-objective");
        Validate(OffspringSelection, SingleObjective.Minimize).Diagnostics.ShouldBeEmpty();
    }

    // The refiner reads a variable only when it fits an expression that holds a constant too. The smallest one has three nodes.
    [Fact]
    public void FittingData_MayLackAVariableWhereNothingIsFitted()
    {
        var refiner = new NumericParameterFittingRefiner { FittingData = Data("other", [1.0]) };

        SearchConfigurationValidation.Validate(refiner, FixedConstantSpace).Diagnostics.ShouldBeEmpty();
        SearchConfigurationValidation.Validate(refiner with { MaximumIterations = 0 }, TreeSpace).Diagnostics.ShouldBeEmpty();
        SearchConfigurationValidation.Validate(refiner, TreeSpace with { MaximumLength = 2 }).Diagnostics.ShouldBeEmpty();
        SearchConfigurationValidation.Validate(refiner, TreeSpace with { MaximumDepth = 1 }).Diagnostics.ShouldBeEmpty();
        SearchConfigurationValidation.Validate(refiner, TreeSpace with { MaximumLength = 3, MaximumDepth = 2 }).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("FittingData");
    }

    [Fact]
    public void FittingData_NeedsOneNumberPerRowForEachVariable()
    {
        var spectrum = new DataFrame([Series.FromRows("x", [[1.0]])]);
        var refiner = new NumericParameterFittingRefiner { FittingData = new(spectrum, new Series<double>("y", [1.0])) };

        var diagnostic = SearchConfigurationValidation.Validate(refiner, TreeSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("FittingData");
        diagnostic.Message.ShouldContain("'x'");
    }

    // Only a symbol from outside could read the other column.
    [Fact]
    public void FittingData_NeedsAllInputs()
    {
        var inputs = new DataSchema([new("x"), new("z")]);
        var searchSpace = new ExpressionTreeSearchSpace(5, 3, [Symbols.Addition, Symbols.Variable(["x"]), Symbols.Parameter()], inputs);
        var refiner = new NumericParameterFittingRefiner { FittingData = Data("x", [1.0]) };

        var diagnostic = SearchConfigurationValidation.Validate(refiner, searchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("FittingData");
        diagnostic.Message.ShouldContain("Column 'z' is missing.");
    }

    [Fact]
    public void FittingData_NamesEveryMissingVariableAtOnce()
    {
        var searchSpace = new ExpressionTreeSearchSpace(5, 3, [.. Symbols.MinimalOperations, Symbols.Variable(["x", "y", "z"]), Symbols.Parameter()]);
        var refiner = new NumericParameterFittingRefiner { FittingData = Data("y", [1.0]) };

        var diagnostic = SearchConfigurationValidation.Validate(refiner, searchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Message.ShouldContain("'x'");
        diagnostic.Message.ShouldContain("'z'");
        diagnostic.Message.ShouldNotContain("'y'");
    }

    // Each override is checked against the search space on its own, so both are reported together. The contract check
    // adds that bounds outside the search space do not keep the creator's output inside it.
    [Fact]
    public void UniformCreatorBounds_AreReportedOnEachOverride()
    {
        var creator = new UniformRealCreator { Minimum = -2.0, Maximum = double.PositiveInfinity };

        SearchConfigurationValidation.Validate(creator, RealSpace).Diagnostics.Select(diagnostic => $"{diagnostic.Code} {diagnostic.Path}: {diagnostic.Message}").ShouldBe([
            "invalid-setting Minimum: The minimum must not be below the search space minimum.",
            "invalid-setting Maximum: The maximum must be finite.",
            "incompatible-invariant : UniformDistributedCreator does not ensure Bounds([-1], [1]), which BoundedRealVectorSearchSpace requires of its members, so its output may leave the search space."
        ]);
    }

    // Bounds of incompatible lengths cannot be compared with the search space's, which must not hide their reports.
    [Fact]
    public void UniformCreatorBoundsOfAnotherLength_AreReportedOnEachOverride()
    {
        var searchSpace = new BoundedRealVectorSearchSpace(2, new RealVector(-1, -1), new RealVector(1, 1));
        var creator = new UniformRealCreator { Minimum = new RealVector(0, 0, 0), Maximum = new RealVector(1, 1, 1, 1) };

        SearchConfigurationValidation.Validate(creator, searchSpace).Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(["Minimum", "Maximum", ""]);
    }

    // Unset fitting data falls back to the problem's training data, so that data needs rows instead.
    [Fact]
    public void FittingData_MustBeSetWhereTheProblemHasNoTrainingRows()
    {
        var refiner = new NumericParameterFittingRefiner();
        var execution = ExecutionSignature.For<ExpressionTreeSearchSpace, SymbolicRegressionProblem, PopulationState<ExpressionTree>>();
        ValidationReport ValidateOn(RegressionData trainingData)
        {
            return SearchConfigurationValidation.Validate(refiner, new SymbolicRegressionProblem(trainingData, TreeSpace), execution);
        }

        ValidateOn(Data("x", [])).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("FittingData");
        ValidateOn(Data("x", [1.0])).Diagnostics.ShouldBeEmpty();
        SearchConfigurationValidation.Validate(refiner with { FittingData = Data("x", [1.0]) }, new SymbolicRegressionProblem(Data("x", []), TreeSpace), execution)
            .Diagnostics.ShouldBeEmpty();
    }

    private static (Func<ValidationReport>, string, Func<ValidationReport>) Over(IConfigurationNode rejected, string path, IConfigurationNode accepted)
    {
        return Over(rejected, path, accepted, RealSpace);
    }

    private static (Func<ValidationReport>, string, Func<ValidationReport>) Over<TCandidate>(IConfigurationNode rejected, string path, IConfigurationNode accepted, ISearchSpace<TCandidate> searchSpace)
    {
        return (() => SearchConfigurationValidation.Validate(rejected, searchSpace), path, () => SearchConfigurationValidation.Validate(accepted, searchSpace));
    }

    private static ValidationReport Validate(IConfigurationNode configuration, ObjectiveDirections objective)
    {
        var problem = FuncProblem.Create(static (RealVector vector) => vector[0], RealSpace, objective);
        var execution = configuration switch
        {
            HillClimber<RealVector> or RandomSearch<RealVector> => ExecutionSignature.For<BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>, SingleSolutionState<RealVector>>(),
            OffspringSelectionGeneticAlgorithm<RealVector> => ExecutionSignature.For<BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>, OffspringSelectionState<RealVector>>(),
            CMAEvolutionStrategy => ExecutionSignature.For<BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>, CMAEvolutionStrategyState>(),
            ParticleSwarmOptimization => ExecutionSignature.For<
                BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>, ParticleSwarmState>(),
            _ => ExecutionSignature.For<BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>, PopulationState<RealVector>>()
        };
        return SearchConfigurationValidation.Validate(configuration, problem, execution);
    }

    // A consumer's schedule that needs the offspring generation limit states so, and is checked like the built-in ramp.
    private sealed record HalfwayFactor : ComparisonFactor
    {
        public override bool RequiresGenerationLimit => true;

        public override double GetValue(int generation, int? maximumOffspringGenerations) => 2 * generation < maximumOffspringGenerations ? 0 : 1;
    }

    // A consumer's aggregator that ranks by the problem's order states so, and is checked like the built-in ones.
    private sealed record FirstRankedAggregator : IObjectiveVectorAggregator
    {
        public bool RequiresTotalOrder => true;

        public ObjectiveVector Aggregate(IReadOnlyList<ObjectiveVector> objectiveVectors, ObjectiveDirections objectiveDirections)
        {
            return objectiveVectors.Best(objectiveDirections);
        }
    }

    private static RegressionData Data(string variable, double[] values)
    {
        return new(new DataFrame([Series<double>.FromOwnedArray(variable, [.. values])]), Series<double>.FromOwnedArray("y", [.. values]));
    }
}
