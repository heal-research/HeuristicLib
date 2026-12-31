#region imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
#endregion imports
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using static HEAL.HeuristicLib.Configuration.ConfigurationCompatibility;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

// The examples of the configuration task pages: catalogs, descriptions, compatibility, documents, construction and
// persistence. All pages use a genetic algorithm with Gaussian mutation on the four-dimensional Sphere problem.
public sealed class CatalogGuideSpecs
{
    private static readonly CompatibilityReason ChildrenDecide =
        new(ConfigurationCodes.ChildrenRequired, "Execution support depends on the selected children.");

    private static readonly ProblemSignature SphereProblem = ProblemSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem>();

    private static readonly ExecutionSignature Sphere =
        ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

    private static readonly ExecutionSignature Unbounded =
        ExecutionSignature.For<ISearchSpace<RealVector>, IProblem<RealVector, ISearchSpace<RealVector>>, PopulationState<RealVector>>();

    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Fact]
    public void DiscoverTheCoreCatalog()
    {
        #region catalog-discover
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        catalog.Validate().ThrowIfInvalid();

        var mutator = catalog.Types["RealVector.GaussianMutator"];
        #endregion catalog-discover

        mutator.ShouldBe(typeof(GaussianMutator));
        catalog.Types["GeneticAlgorithm"].ShouldBe(typeof(GeneticAlgorithm<>));
        // The list of core entries on the catalogs page.
        catalog.Types.Keys.ShouldBe<string>(
        [
            "GeneticAlgorithm", "OffspringSelectionGeneticAlgorithm", "EvolutionStrategy", "NSGA2", "GSEMO",
            "AlpsGeneticAlgorithm", "IslandGeneticAlgorithm",
            "CMAEvolutionStrategy", "ParticleSwarmOptimization", "RandomSearch", "CycleAlgorithm", "PipelineAlgorithm",
            "SharingAlgorithm", "StateTerminatedAlgorithm", "OperatorCountBudgetAlgorithm",
            "OperatorDurationBudgetAlgorithm", "AlgorithmDurationBudgetAlgorithm", "CountedAlgorithm", "TimedAlgorithm", "NamedAlgorithm",
            "ObservedAlgorithm", "ObservedOperator", "BestSoFarAnalyzer", "EveryObservationRetention", "EveryNthRetention",
            "OnChangeRetention", "LatestOnlyRetention",
            "RealVector.NormalDistributedCreator", "RealVector.UniformDistributedCreator",
            "RealVector.BlendAlphaBetaCrossover", "RealVector.BlendAlphaCrossover",
            "RealVector.BoundedSimulatedBinaryCrossover", "RealVector.DiscreteCrossover", "RealVector.HeuristicCrossover",
            "RealVector.LocalCrossover", "RealVector.RandomConvexCrossover", "RealVector.SimulatedBinaryCrossover",
            "RealVector.SinglePointCrossover", "RealVector.UniformArithmeticCrossover",
            "RealVector.BreederGeneticAlgorithmMutator", "RealVector.GaussianMutator", "RealVector.NonUniformMutator",
            "RealVector.PolynomialMutator", "RealVector.UniformMutator", "IntegerVector.NormalDistributedCreator",
            "IntegerVector.UniformDistributedCreator", "IntegerVector.DiscreteCrossover",
            "IntegerVector.RoundedBlendAlphaBetaCrossover", "IntegerVector.RoundedBlendAlphaCrossover",
            "IntegerVector.RoundedHeuristicCrossover", "IntegerVector.RoundedLocalCrossover",
            "IntegerVector.RoundedUniformArithmeticCrossover", "IntegerVector.SinglePointCrossover",
            "IntegerVector.RoundedNormalMutator", "IntegerVector.UniformMutator", "BoolVector.RandomBoolVectorCreator",
            "BoolVector.BitUniformCrossover", "BoolVector.NPointCrossover", "BoolVector.BitFlipMutator",
            "BoolVector.BitSwapMutator",
            "Permutation.RandomPermutationCreator", "Permutation.CosaCrossover", "Permutation.CyclicCrossover",
            "Permutation.CyclicCrossover2", "Permutation.EdgeRecombinationCrossover",
            "Permutation.MaximalPreservativeCrossover", "Permutation.OrderBasedCrossover", "Permutation.OrderCrossover",
            "Permutation.OrderCrossover2", "Permutation.PartiallyMatchedCrossover", "Permutation.PositionBasedCrossover",
            "Permutation.UniformLikeCrossover", "Permutation.InsertionMutator", "Permutation.InversionMutator",
            "Permutation.ScrambleMutator", "Permutation.Swap3Mutator", "Permutation.SwapMutator",
            "Permutation.TranslocationInversionMutator", "Permutation.TranslocationMutator",
            "BestSelector", "WorstSelector", "RandomSelector", "TournamentSelector", "ProportionalSelector", "LinearRankSelector",
            "GeneralizedRankSelector", "ParetoCrowdingTournamentSelector", "EliteSelector", "GenderSpecificSelector",
            "ObjectiveProjectingSelector", "OrderedParentPairsSelector", "DistinctParentPairsSelector",
            "MixedSelector", "PreselectingSelector", "SelectionReplacer",
            "CommaSelectionReplacer", "PlusSelectionReplacer", "ElitismReplacer", "ParetoCrowdingReplacer",
            "ChoosePerItemOperator", "ChoosePerInvocationOperator", "LimitEvaluator", "RelativeQualityEvaluator",
            "AfterElapsedTimeTerminator", "AfterOperatorDurationTerminator", "TargetTerminator",
            "RandomCrossover", "SelectFirstParentCrossover", "SelectSecondParentCrossover", "NoChangeMutator",
            "ProblemEvaluator", "RefinementEvaluator", "NoChangeRefiner", "AfterIterationsTerminator", "AfterOperatorCountTerminator", "StagnationTerminator",
            "NeverTerminator", "AllTerminator", "AnyTerminator", "IdentityInterceptor", "CountedOperator",
            "TimedOperator", "NamedOperator", "RetryOperator", "PipelineOperator", "IteratedOperator", "CycleOperator", "TriggeredOperator",
            "BestOfOperator", "MutatedCreator", "RefinedCreator", "MutatedCrossover", "RefinedCrossover", "RefinedMutator",
            "MutationRefiner", "RefinementMutator", "CreationMutator", "CrossoverMutator", "ConditionalMutator", "ConditionalRefiner",
            "ConditionalEvaluator", "InSearchSpaceCondition", "OutsideSearchSpaceCondition", "Counter",
            "Duration", "CounterClock", "DurationClock", "ElapsedClock", "EveryNthIterationTrigger", "OnChangeTrigger",
            "ScaleAdaptation", "OffsetAdaptation", "RepeatingEvaluator", "CachingEvaluator", "KeyedCachingEvaluator",
            "ImprovementCheckingRefiner", "ImprovementCheckingMutator", "MeanObjectiveVectorAggregator", "MedianObjectiveVectorAggregator",
            "BestObjectiveVectorAggregator", "WorstObjectiveVectorAggregator", "DefaultImprovementCriterion",
            "StrictlyBetterCriterion", "NotWorseCriterion", "DominanceCriterion", "MinimumImprovementCriterion",
            "MinimumRelativeImprovementCriterion", "FixedComparisonFactor", "LinearComparisonFactor", "LinearAgingScheme", "FibonacciAgingScheme",
            "PolynomialAgingScheme", "ExponentialAgingScheme", "RingMigrationTopology", "FullyConnectedMigrationTopology",
            "GlobalSwarmTopology", "RingSwarmTopology", "RandomSwarmTopology",
            "IdentityCacheKeySelector"
        ], ignoreOrder: true);
        catalog.Options.Values.ShouldBe<string>(["Calls", "Iterations", "Creation", "Crossover", "Evaluation", "Interception", "Mutation", "Refinement",
            "Replacement", "Selection", "Termination"], ignoreOrder: true);
    }

    [Fact]
    public void RestrictTheCatalogToTheChoicesAHostOffers()
    {
        var catalog = Catalog;

        #region catalog-restrict
        var offered = catalog.Where((id, _) => id is "GeneticAlgorithm" or "TournamentSelector" or "ProblemEvaluator"
            or "RealVector.UniformDistributedCreator" or "RealVector.DiscreteCrossover" or "RealVector.GaussianMutator");
        offered.Validate().ThrowIfInvalid();
        #endregion catalog-restrict

        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
        Offered(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", Sphere))
            .ShouldContain("RealVector.UniformMutator");
        Offered(offered.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", Sphere)).ShouldBe<string>(["RealVector.GaussianMutator"]);
        // Filtering configurations keeps the options, and the original catalog stays unchanged.
        offered.Options.Count.ShouldBe(catalog.Options.Count);
        catalog.Types.ContainsKey("PipelineOperator").ShouldBeTrue();
    }

    [Fact]
    public void AnOmittedDefaultStillNeedsItsCatalogEntry()
    {
        var catalog = Catalog;
        var document = CompleteDocument();

        #region catalog-default-child
        var noTournament = catalog.Where((id, _) => id != "TournamentSelector");
        #endregion catalog-default-child

        // The document omits the selector, so only construction meets the default TournamentSelector.
        noTournament.CheckBuild<IAlgorithm<RealVector>>(document).IsValid.ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => noTournament.Build<IAlgorithm<RealVector>>(document)).Message.ShouldContain("Selector");
        catalog.Build<IAlgorithm<RealVector>>(document).ShouldBeOfType<GeneticAlgorithm<RealVector>>()
            .Selector.ShouldBeOfType<TournamentSelector<RealVector>>();
    }

    [Fact]
    public void DescribeTheGeneticAlgorithmForARealVectorSlot()
    {
        #region describe-algorithm
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var open = catalog.Describe("GeneticAlgorithm");
        var algorithm = open.Bind<IAlgorithm<RealVector>>();
        var mutator = algorithm.Parameters["Mutator"];
        #endregion describe-algorithm

        open.IsBound.ShouldBeFalse();
        algorithm.IsBound.ShouldBeTrue();
        algorithm.ConfigurationType.ShouldBe(typeof(GeneticAlgorithm<RealVector>));
        algorithm.TypeArguments.ShouldBe([typeof(RealVector)]);
        mutator.ValueType.ShouldBe(typeof(IOperator<Mutation, RealVector>));
        (mutator.Participation, mutator.IsRequired, mutator.IsNullable, mutator.IsList, mutator.HasKnownDefault)
            .ShouldBe((ParameterParticipation.Child, true, false, false, false));

        // The genetic algorithm table on the descriptions page.
        algorithm.Parameters.Keys.ShouldBe<string>(
        [
            "PopulationSize", "Creator", "Crossover", "Mutator", "Terminator", "Evaluator", "Reevaluation", "Refiner",
            "MaximumGenerations", "Elites", "NumberOfOffspring", "MutationRate", "Selector", "Interceptor"
        ], ignoreOrder: true);
        open.Parameters.Values.ShouldAllBe(parameter => !parameter.HasKnownDefault);
        algorithm.Parameters.Values.ShouldAllBe(parameter => parameter.HasKnownDefault != parameter.IsRequired);
        algorithm.Parameters["PopulationSize"].DefaultValue.ShouldBe(100);
        algorithm.Parameters["MaximumGenerations"].DefaultValue.ShouldBe(1000);
        algorithm.Parameters["MutationRate"].DefaultValue.ShouldBe(0.1);
        algorithm.Parameters["Selector"].DefaultValue.ShouldBe(new TournamentSelector<RealVector>(2));
        algorithm.Parameters["Terminator"].DefaultValue.ShouldBeNull();
        Input(algorithm, "Creator").ShouldBe(Child(required: true, nullable: false));
        Input(algorithm, "Crossover").ShouldBe(Child(required: true, nullable: false));
        Input(algorithm, "Mutator").ShouldBe(Child(required: true, nullable: false));
        Input(algorithm, "PopulationSize").ShouldBe(Setting(required: false, nullable: false, new ParameterShape.Integer()));
        Input(algorithm, "MaximumGenerations").ShouldBe(Setting(required: false, nullable: true, new ParameterShape.Integer()));
        Input(algorithm, "MutationRate").ShouldBe(Setting(required: false, nullable: false, new ParameterShape.Real()));
        Input(algorithm, "Selector").ShouldBe(Child(required: false, nullable: false));
        Input(algorithm, "Terminator").ShouldBe(Child(required: false, nullable: true));

        #region describe-mutator
        var gaussian = catalog.Describe("RealVector.GaussianMutator");
        var positions = gaussian.Parameters["Positions"];
        #endregion describe-mutator

        // The Gaussian mutator table on the descriptions page.
        gaussian.IsBound.ShouldBeTrue();
        gaussian.Parameters.Keys.ShouldBe<string>(["Positions", "MutationStrength", "MutationStrengthAdaptation"], ignoreOrder: true);
        gaussian.Parameters.Values.ShouldAllBe(parameter => parameter.DefaultValue == null);
        positions.ValueType.ShouldBe(typeof(CountOrFraction));
        Input(gaussian, "Positions").ShouldBe(Setting(required: true, nullable: false,
            new ParameterShape.Choice([("Count", new ParameterShape.Integer()), ("Fraction", new ParameterShape.Real())])));
        Input(gaussian, "MutationStrength").ShouldBe(Setting(required: true, nullable: false, new ParameterShape.Real()));
        Input(gaussian, "MutationStrengthAdaptation").ShouldBe(Child(required: false, nullable: true));
        gaussian.Parameters["MutationStrengthAdaptation"].Parameter.ShouldNotBeNull();

        // A constructor default is known before binding.
        catalog.Describe("CountedOperator").Parameters["Metric"].HasKnownDefault.ShouldBeTrue();
        var metric = catalog.Describe("CountedOperator").Bind(mutator.ValueType).Parameters["Metric"];
        metric.HasKnownDefault.ShouldBeTrue();
        metric.DefaultValue.ShouldBe(OperatorCountMetric.Invocations);
    }

    [Fact]
    public void DescribeAListAndAChoiceForTheSlotTheyFill()
    {
        var catalog = Catalog;
        var mutator = catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().Parameters["Mutator"];

        #region describe-list
        var pipeline = catalog.Describe("PipelineOperator").Bind(mutator.ValueType);
        var children = pipeline.Parameters["ChildOperators"];
        #endregion describe-list

        pipeline.ConfigurationType.ShouldBe(typeof(PipelineOperator<Mutation, RealVector>));
        (children.IsList, children.IsRequired, children.Participation).ShouldBe((true, true, ParameterParticipation.Child));
        children.ValueType.ShouldBe(mutator.ValueType);

        // The observation of a counted algorithm is chosen by name and stays open after binding to an algorithm slot.
        var counted = catalog.Describe("CountedAlgorithm").Bind<IAlgorithm<RealVector, PopulationState<RealVector>>>();
        counted.IsBound.ShouldBeFalse();
        counted.Parameters["Observation"].Choices.ShouldBe(["Calls", "Iterations"]);
        counted.Parameters["Observation"].IsRequired.ShouldBeTrue();
    }

    [Fact]
    public void DescribeAnInputToAClientWithoutClrTypes()
    {
        var catalog = Catalog;

        #region describe-json
        var json = catalog.Describe("RealVector.GaussianMutator").ToJson();
        #endregion describe-json

        InputJson(json, "Positions").ShouldBe(
            """{"key":"Positions","description":"The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a per-position probability, expected in \u0060[0, 1]\u0060, and \u00601.0\u0060 means all positions.","required":true,"nullable":false,"participation":"setting","shape":{"kind":"choice","alternatives":{"Count":{"kind":"integer"},"Fraction":{"kind":"real"}}}}""");
        // The JSON block on the descriptions page, indented for reading.
        Indented(InputJson(json, "Positions")).ShouldBe(Lf("""
            {
              "key": "Positions",
              "description": "The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a per-position probability, expected in `[0, 1]`, and `1.0` means all positions.",
              "required": true,
              "nullable": false,
              "participation": "setting",
              "shape": {
                "kind": "choice",
                "alternatives": {
                  "Count": {
                    "kind": "integer"
                  },
                  "Fraction": {
                    "kind": "real"
                  }
                }
              }
            }
            """));
        InputJson(json, "MutationStrengthAdaptation").ShouldBe(
            """{"key":"MutationStrengthAdaptation","description":"Scales \u0060MutationStrength\u0060 during the run, or \u0060null\u0060 to leave it unchanged.","required":false,"nullable":true,"participation":"child","shape":{"kind":"configuration"},"defaultValue":null}""");
    }

    [Fact]
    public void FindAlgorithmsBeforeADraftExists()
    {
        #region compatibility-root
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var problem = ProblemSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem>();

        var roots = catalog.FindCompatible(typeof(IAlgorithm<RealVector>), problem);
        var geneticAlgorithm = roots.Single(match => match.Description.Id == "GeneticAlgorithm");
        #endregion compatibility-root

        problem.ShouldBe(SphereProblem);
        geneticAlgorithm.Compatibility.ShouldBe(Conditional);
        geneticAlgorithm.Reason.ShouldBe(ChildrenDecide);
        geneticAlgorithm.Description.ConfigurationType.ShouldBe(typeof(GeneticAlgorithm<RealVector>));
        roots.Single(match => match.Description.Id == "RealVector.GaussianMutator").Compatibility.ShouldBe(Incompatible);

        #region compatibility-root-state
        var execution = ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

        var populationBased = catalog.FindCompatible(typeof(IAlgorithm<RealVector>), execution);
        #endregion compatibility-root-state

        execution.ShouldBe(Sphere);
        Offered(roots).ShouldContain("CMAEvolutionStrategy");
        Offered(populationBased).ShouldNotContain("CMAEvolutionStrategy");
        Offered(populationBased).ShouldContain("GeneticAlgorithm");
        roots.Select(match => match.Description.Id).ShouldBe<string>(catalog.Types.Keys.Order(StringComparer.Ordinal));
        Should.Throw<ArgumentException>(() => catalog.FindCompatible(typeof(IAlgorithm<>)));
    }

    [Fact]
    public void FindMutatorsForTheMutationSlot()
    {
        var catalog = Catalog;
        var problem = SphereProblem;
        var execution = Sphere;

        #region compatibility-slot
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
        var mutators = catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", problem)
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
            .Select(match => new { match.Description.Id, match.Compatibility, match.Reason })
            .ToArray();
        #endregion compatibility-slot

        // The compatibility table on the page, with and without an execution.
        mutators.Where(match => match.Id is "CountedOperator" or "PipelineOperator" or "RealVector.GaussianMutator")
            .Select(match => (match.Id, match.Compatibility, match.Reason)).ShouldBe<(string, ConfigurationCompatibility, CompatibilityReason?)>(
        [
            ("CountedOperator", Conditional, ChildrenDecide),
            ("PipelineOperator", Conditional, ChildrenDecide),
            ("RealVector.GaussianMutator", Compatible, null)
        ]);
        string[] quoted = ["CountedOperator", "PipelineOperator", "RealVector.GaussianMutator"];
        Offered(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator")).Intersect(quoted).ShouldBe(quoted);
        Gaussian(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator"))
            .ShouldBe((Conditional, new CompatibilityReason(ConfigurationCodes.ExecutionUnknown, "Execution requirements remain unchecked.")));
        Gaussian(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", Unbounded))
            .ShouldBe((Incompatible, new CompatibilityReason(ValidationCodes.UnsupportedExecution, "The declared search space, problem or search state rejects this execution.")));
        Offered(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", Unbounded)).Intersect(quoted).ShouldBe(["CountedOperator", "PipelineOperator"]);

        // An execution describes the slot itself, which here runs under the execution of the algorithm.
        Decisions(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", problem)).ShouldBe(Decisions(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", execution)));

        // The description of a slot answers the same as its path in a draft.
        var slot = catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().Parameters["Mutator"];
        Decisions(catalog.FindCompatible(slot, execution)).ShouldBe(Decisions(catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", execution)));
        Should.Throw<ArgumentException>(() => catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "PopulationSize", execution));
    }

    [Fact]
    public void AskWhatCouldReplaceAChild()
    {
        var catalog = Catalog;
        var execution = Sphere;

        // The current mutator does not constrain its replacements.
        Decisions(catalog.FindCompatible<IAlgorithm<RealVector>>(CompleteDocument(), "Mutator", execution))
            .ShouldBe(Decisions(catalog.FindCompatible<IAlgorithm<RealVector>>(
                new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm")), "Mutator", execution)));

        #region compatibility-replace
        var cycle = new ConfigurationDocument(new ConfigurationDefinition("CycleAlgorithm",
        [
            ("Algorithms", new ConfigurationValue.Sequence([new ConfigurationDefinition("GeneticAlgorithm")]))
        ]));

        var replacing = catalog.FindCompatible<IAlgorithm<RealVector>>(cycle, "Algorithms[0]");
        var appending = catalog.FindCompatible<IAlgorithm<RealVector>>(cycle, "Algorithms[1]");
        #endregion compatibility-replace

        var replacement = replacing.Single(match => match.Description.Id == "SharingAlgorithm");
        replacement.Compatibility.ShouldBe(Conditional);
        replacement.Description.IsBound.ShouldBeFalse();
        appending.Single(match => match.Description.Id == "SharingAlgorithm").Description.ConfigurationType
            .ShouldBe(typeof(SharingAlgorithm<RealVector, PopulationState<RealVector>>));
        cycle.Root.Parameters["Algorithms"].ShouldBeOfType<ConfigurationValue.Sequence>().Items.Count.ShouldBe(1);
    }

    [Fact]
    public void WriteAndEditADraft()
    {
        #region documents-draft
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("PopulationSize", 50),
            ("Mutator", new ConfigurationValue.Reference("mutation"))
        ]),
        [
            ("mutation", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1)]))
        ]);
        #endregion documents-draft

        #region documents-edit
        var edited = draft
            .WithParameterValue("Mutator.MutationStrength", 0.1)
            .WithParameterValue("MaximumGenerations", 20);

        var link = edited.GetParameterValue("Mutator");
        var strength = edited.GetParameterValue("Mutator.MutationStrength");
        #endregion documents-edit

        link.ShouldBe(new ConfigurationValue.Reference("mutation"));
        strength.ShouldBe(new ConfigurationValue.Real(0.1));
        edited.Definitions["mutation"].Parameters["MutationStrength"].ShouldBe(new ConfigurationValue.Real(0.1));
        draft.Definitions["mutation"].Parameters.ContainsKey("MutationStrength").ShouldBeFalse();
        edited.ValidateReferences().IsValid.ShouldBeTrue();
        // A named definition is reported at its own path.
        Catalog.CheckBuild<IAlgorithm<RealVector>>(draft).Diagnostics.Select(diagnostic => diagnostic.Path)
            .ShouldBe<string>(["root.Creator", "root.Crossover", "definitions[\"mutation\"].MutationStrength"], ignoreOrder: true);

        // A leaf needs its owner, and an unknown type stays editable without a catalog.
        Should.Throw<KeyNotFoundException>(() => edited.WithParameterValue("Creator.MaxDegreeOfParallelism", 2));
        var vendor = edited.WithParameterValue("Selector", new ConfigurationDefinition("Vendor.Roulette", [("Pressure", 2)]));
        ConfigurationJson.Read(ConfigurationJson.Write(vendor)).ShouldBe(vendor);
        // Replacing the slot rewires it and keeps the definition.
        var rewired = edited.WithParameterValue("Mutator", new ConfigurationDefinition("PipelineOperator"));
        rewired.Definitions.ContainsKey("mutation").ShouldBeTrue();
        // Maps compare by their entries.
        new ConfigurationDefinition("Type", [("A", 1), ("B", 2)]).ShouldBe(new ConfigurationDefinition("Type", [("B", 2), ("A", 1)]));

        #region documents-null
        var unlimited = edited.WithParameterValue("MaximumGenerations", ConfigurationValue.Null);
        var defaultLimit = edited.WithoutParameterValue("MaximumGenerations");
        #endregion documents-null

        unlimited.Root.Parameters["MaximumGenerations"].ShouldBe(ConfigurationValue.Null);
        defaultLimit.Root.Parameters.ContainsKey("MaximumGenerations").ShouldBeFalse();
        Completed(unlimited).MaximumGenerations.ShouldBeNull();
        Completed(defaultLimit).MaximumGenerations.ShouldBe(1000);
        Completed(edited.WithoutParameterValue("PopulationSize")).PopulationSize.ShouldBe(100);

        #region documents-references
        var broken = edited.WithoutDefinition("mutation");
        var report = broken.ValidateReferences();
        #endregion documents-references

        report.ToString().ShouldBe("root.Mutator: Missing definition 'mutation'.");
        ConfigurationJson.Read(ConfigurationJson.Write(broken)).ShouldBe(broken);
    }

    [Fact]
    public void AReferenceSharesOneInstanceAndAnInlineCopyDoesNot()
    {
        ConfigurationDefinition gaussian = new("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)]);
        var linked = new ConfigurationDocument(new ConfigurationDefinition("PipelineOperator",
            [("ChildOperators", new ConfigurationValue.Sequence([new ConfigurationValue.Reference("m"), new ConfigurationValue.Reference("m")]))]),
            [("m", gaussian)]);
        var copied = new ConfigurationDocument(new ConfigurationDefinition("PipelineOperator",
            [("ChildOperators", new ConfigurationValue.Sequence([gaussian, gaussian]))]));

        var shared = Catalog.Build<PipelineOperator<Mutation, RealVector>>(linked);
        var separate = Catalog.Build<PipelineOperator<Mutation, RealVector>>(copied);

        shared.ChildOperators[0].ShouldBeSameAs(shared.ChildOperators[1]);
        separate.ChildOperators[0].ShouldBe(separate.ChildOperators[1]);
        separate.ChildOperators[0].ShouldNotBeSameAs(separate.ChildOperators[1]);
    }

    [Fact]
    public void CheckThenBuildTheRoot()
    {
        var document = CompleteDocument();

        #region construction-build
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        catalog.CheckBuild<IAlgorithm<RealVector>>(document).ThrowIfInvalid();

        var algorithm = catalog.Build<IAlgorithm<RealVector>>(document);
        #endregion construction-build

        var ga = algorithm.ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        ga.Mutator.ShouldBe(new GaussianMutator(1, 0.1));
        ga.PopulationSize.ShouldBe(50);
        ga.MaximumGenerations.ShouldBe(20);
        // Omitted settings take their C# defaults.
        ga.MutationRate.ShouldBe(0.1);
        ga.Selector.ShouldBeOfType<TournamentSelector<RealVector>>();

        #region construction-runtime-root
        Type rootType = typeof(IAlgorithm<RealVector>);
        catalog.CheckBuild(document, rootType).ThrowIfInvalid();
        IConfigurationNode root = catalog.Build(document, rootType);
        #endregion construction-runtime-root

        root.ShouldBe(algorithm);
    }

    [Fact]
    public void CheckBuildListsEveryDefect()
    {
        var catalog = Catalog;
        var document = CompleteDocument();

        #region construction-defects
        var typo = document
            .WithoutParameterValue("Crossover")
            .WithoutParameterValue("Mutator.MutationStrength")
            .WithParameterValue("Mutator.Strength", 0.1);

        Console.WriteLine(catalog.CheckBuild<IAlgorithm<RealVector>>(typo));
        #endregion construction-defects

        PrintedOutput.Lines().ShouldBe(
        [
            "root.Crossover: missing required setting.",
            "root.Mutator.Strength: unknown setting on 'RealVector.GaussianMutator'.",
            "root.Mutator.MutationStrength: missing required setting."
        ]);
        Should.Throw<InvalidOperationException>(() => catalog.Build<IAlgorithm<RealVector>>(typo)).Message.ShouldContain("root.Crossover");
    }

    [Fact]
    public void ValidateAndRunTheBuiltAlgorithm()
    {
        var algorithm = Catalog.Build<IAlgorithm<RealVector>>(CompleteDocument());
        var cancellationToken = TestContext.Current.CancellationToken;

        #region construction-run
        var problem = new TestFunctionProblem(new SphereFunction(4));
        var search = (IAlgorithm<RealVector, PopulationState<RealVector>>)algorithm;
        search.Validate(problem).ThrowIfInvalid();

        var finalState = search.RunToCompletion(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        #endregion construction-run

        finalState.Population.EvaluatedCandidates.Count.ShouldBe(50);
    }

    [Fact]
    public void ADocumentThatBuildsCanStillFailRunValidation()
    {
        var catalog = Catalog;
        var document = CompleteDocument();
        var problem = new TestFunctionProblem(new SphereFunction(4));

        #region construction-validation
        var noPopulation = document.WithParameterValue("PopulationSize", 0);
        var invalid = catalog.Build<IAlgorithm<RealVector, PopulationState<RealVector>>>(noPopulation);

        Console.WriteLine(invalid.Validate(problem));
        #endregion construction-validation

        catalog.CheckBuild<IAlgorithm<RealVector>>(noPopulation).IsValid.ShouldBeTrue();
        PrintedOutput.Lines().ShouldBe(["PopulationSize: must be positive, but is 0"]);
    }

    [Fact]
    public void SaveAndReloadAnAlgorithm()
    {
        #region persistence-save
        var algorithm = GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(),
            new GaussianMutator(positions: 1, mutationStrength: 0.1), populationSize: 50, maximumGenerations: 20);
        #endregion persistence-save

        #region persistence-export
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        catalog.CheckExport(algorithm).ThrowIfInvalid();
        var json = ConfigurationJson.Write(catalog.Export(algorithm));
        #endregion persistence-export

        #region persistence-load
        var loaded = catalog.Build<IAlgorithm<RealVector>>(ConfigurationJson.Read(json));
        #endregion persistence-load

        loaded.ShouldBe(algorithm);
        loaded.ShouldBe(catalog.Build<IAlgorithm<RealVector>>(CompleteDocument()));
        // Export writes the defaults the algorithm received.
        json.ShouldContain("\"type\":\"TournamentSelector\"");
        json.ShouldContain("\"MutationRate\":0.1");
        json.ShouldContain("\"PopulationSize\":50");

        // A graph that fails run validation can still be saved for repair.
        catalog.CheckExport(algorithm with { PopulationSize = 0 }).IsValid.ShouldBeTrue();
        // A token exists only in this process, and the core catalog does not expose its terminator.
        var cancellable = algorithm with { Terminator = new CancellationTokenTerminator<RealVector>(TestContext.Current.CancellationToken) };
        catalog.CheckExport(cancellable).Diagnostics.Select(diagnostic => diagnostic.Path)
            .ShouldBe<string>(["Terminator.CancellationToken", "Terminator"], ignoreOrder: true);
        Should.Throw<InvalidOperationException>(() => catalog.Export(cancellable));
        // The list of shared configurations accepts any type, so only another use determines the candidate type.
        catalog.CheckExport(algorithm.Sharing(new TournamentSelector<RealVector>(2))).ToString().ShouldBe(
            "Shared[0]: a document cannot restore TournamentSelector<RealVector>. Cannot infer TCandidate for 'TournamentSelector'.");
        catalog.CheckExport(algorithm.Sharing(algorithm.Selector)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void SaveAnAnalyzerWithTheSearch()
    {
        var catalog = Catalog;
        var algorithm = GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(),
            new GaussianMutator(positions: 1, mutationStrength: 0.1), populationSize: 50, maximumGenerations: 20);

        #region persistence-analyzer-save
        var best = Analyzer.BestSoFar<RealVector>();
        var observed = algorithm.Substitute(best);
        var json = ConfigurationJson.Write(catalog.Export(observed, new Dictionary<string, IConfigurationNode> { ["best"] = best }));
        #endregion persistence-analyzer-save

#pragma warning disable xUnit1051 // The page shows the call without a token of the test.
        #region persistence-analyzer-load
        var problem = new TestFunctionProblem(new SphereFunction(4));
        var loaded = catalog.Build<GeneticAlgorithm<RealVector>>(ConfigurationJson.Read(json), out var named);

        var run = loaded.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
        run.Complete();
        var curve = run.Result((BestSoFarAnalyzer<RealVector>)named["best"]);
        #endregion persistence-analyzer-load
#pragma warning restore xUnit1051

        curve.Count.ShouldBeGreaterThan(1);
        // The page names the wrapper, its choice and the code for a function.
        ConfigurationJson.Read(json).GetParameterValue("Evaluator").ShouldBeOfType<ConfigurationDefinition>().Type.ShouldBe("ObservedOperator");
        ConfigurationJson.Read(json).GetParameterValue("Evaluator.Observation").ShouldBe(new ConfigurationValue.Text("Evaluation"));
        ConfigurationJson.Read(json).GetParameterValue("Evaluator.Receiver").ShouldBe(new ConfigurationValue.Reference("best"));
        var traced = algorithm.Substitute(algorithm.Mutator.Invocations.Trace(observation => observation.Offspring.Count));
        catalog.CheckExport(traced).Diagnostics.ShouldContain(diagnostic =>
            diagnostic.Path == "Mutator.Receiver.Value" && diagnostic.Code == ConfigurationCodes.RuntimeOnly);
    }

    [Fact]
    public void SaveADraftBeforeItCanBeBuilt()
    {
        #region persistence-draft
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("PopulationSize", 50),
            ("Mutator", new ConfigurationValue.Reference("mutation"))
        ]),
        [
            ("mutation", new ConfigurationDefinition("RealVector.GaussianMutator",
            [
                ("Positions", 1),
                ("MutationStrength", 0.1)
            ]))
        ]);

        var json = ConfigurationJson.Write(draft);
        var reopened = ConfigurationJson.Read(json);
        #endregion persistence-draft

        reopened.ShouldBe(draft);
        // The JSON block on the persistence page, indented for reading.
        Indented(json).ShouldBe(Lf("""
            {
              "version": 1,
              "root": {
                "type": "GeneticAlgorithm",
                "parameters": {
                  "Mutator": {
                    "$ref": "mutation"
                  },
                  "PopulationSize": 50
                }
              },
              "definitions": {
                "mutation": {
                  "type": "RealVector.GaussianMutator",
                  "parameters": {
                    "MutationStrength": 0.1,
                    "Positions": 1
                  }
                }
              }
            }
            """));
        // A fraction of all positions keeps its kind through a JavaScript client.
        ConfigurationJson.Write(draft.WithParameterValue("Mutator.Positions", 1.0)).ShouldContain("\"Positions\":{\"$real\":\"1\"}");
        Catalog.CheckBuild<IAlgorithm<RealVector>>(reopened).IsValid.ShouldBeFalse();
    }

    private static ConfigurationDocument CompleteDocument()
    {
        #region construction-document
        var document = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
            ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
            ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator",
            [
                ("Positions", 1),
                ("MutationStrength", 0.1)
            ])),
            ("PopulationSize", 50),
            ("MaximumGenerations", 20)
        ]));
        #endregion construction-document
        return document;
    }

    private static GeneticAlgorithm<RealVector> Completed(ConfigurationDocument draft)
    {
        var complete = draft
            .WithParameterValue("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator"))
            .WithParameterValue("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover"));
        return Catalog.Build<GeneticAlgorithm<RealVector>>(complete);
    }

    private static string[] Offered(IEnumerable<ConfigurationMatch> matches)
    {
        return [.. matches.Where(match => match.Compatibility != Incompatible).Select(match => match.Description.Id)];
    }

    private static (ConfigurationCompatibility Compatibility, CompatibilityReason? Reason) Gaussian(IEnumerable<ConfigurationMatch> matches)
    {
        var gaussian = matches.Single(match => match.Description.Id == "RealVector.GaussianMutator");
        return (gaussian.Compatibility, gaussian.Reason);
    }

    private static (string Id, ConfigurationCompatibility Compatibility, CompatibilityReason? Reason)[] Decisions(IEnumerable<ConfigurationMatch> matches)
    {
        return [.. matches.Select(match => (match.Description.Id, match.Compatibility, match.Reason))];
    }

    private static (ParameterParticipation, bool, bool, ParameterShape) Input(ConfigurationDescription description, string key)
    {
        var input = description.Parameters[key];
        return (input.Participation, input.IsRequired, input.IsNullable, input.Shape);
    }

    private static (ParameterParticipation, bool, bool, ParameterShape) Child(bool required, bool nullable)
    {
        return (ParameterParticipation.Child, required, nullable, new ParameterShape.Configuration());
    }

    private static (ParameterParticipation, bool, bool, ParameterShape) Setting(bool required, bool nullable, ParameterShape shape)
    {
        return (ParameterParticipation.Setting, required, nullable, shape);
    }

    private static string InputJson(string json, string key)
    {
        var parameters = JsonNode.Parse(json)!["parameters"]!.AsArray();
        return parameters.Single(parameter => parameter!["key"]!.GetValue<string>() == key)!.ToJsonString();
    }

    private static string Indented(string json)
    {
        return Lf(JsonNode.Parse(json)!.ToJsonString(IndentedJson));
    }

    private static string Lf(string text)
    {
        return text.ReplaceLineEndings("\n");
    }
}
