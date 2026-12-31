namespace HEAL.HeuristicLib.Tests.Execution;

// Which configurations are asked whether they support a run, and about which run.
public class ExecutionSupportTests
{
    private static readonly ExecutionSignature Run = For<RunSpace>();
    private static readonly ExecutionSignature Inner = For<InnerSpace>();

    private static readonly IProblem<int, RunSpace> RunProblem = new BaseProblem();

    private static readonly IOperator<Creation, int> ForRun = new CreatorFor<RunSpace>();
    private static readonly IOperator<Creation, int> ForInner = new CreatorFor<InnerSpace>();

    private static ExecutionSignature For<TSearchSpace>()
        where TSearchSpace : class, ISearchSpace<int> =>
        ExecutionSignature.For<TSearchSpace, IProblem<int, TSearchSpace>, ISearchState>();

    // A rank-one array with a lower bound other than zero is not a vector, and C# cannot name it.
    [Fact]
    public void ExecutionDescription_PreservesArrayRanks()
    {
        ExecutionSignature.Describe(typeof(ISearchSpace<double[,]>), typeof(double[][,]), typeof(PopulationState<List<int>[,,]>))
            .ShouldBe("ISearchSpace<Double[,]> with Double[][,] producing PopulationState<List<Int32>[,,]>");
        ExecutionSignature.Describe(typeof(int[]), typeof(int).MakeArrayType(1))
            .ShouldBe("Int32[] with Int32[*]");
    }

    [Fact]
    public void AnUnsetOptionalSlot_IsSupported()
    {
        Run.Supports(null).ShouldBeTrue();
        Run.Supports(new Several([null!])).ShouldBeTrue();
    }

    [Fact]
    public void ADeclaredChild_IsAskedAboutTheExecutionOfItsOwner()
    {
        Run.Supports(new Passing(ForRun)).ShouldBeTrue();
        Run.Supports(new Passing(ForInner)).ShouldBeFalse();
        Run.Supports(new Passing(new Passing(ForInner))).ShouldBeFalse();
    }

    // These answered yes for any child before, because each left out the hand-written forward.
    [Fact]
    public void ACompositionWritesNoCodeToAnswerForItsChildren()
    {
        Run.Supports(new EliteSelector<int>(new SelectorFor<RunSpace>())).ShouldBeTrue();
        Run.Supports(new EliteSelector<int>(new SelectorFor<InnerSpace>())).ShouldBeFalse();
        Run.Supports(new PredefinedCandidatesCreator<int>([1], ForRun)).ShouldBeTrue();
        Run.Supports(new PredefinedCandidatesCreator<int>([1], ForInner)).ShouldBeFalse();
    }

    [Fact]
    public void ChildExecution_IsTheOwnersUnlessTheParameterStatesAnother()
    {
        ((IParameter)Passing.ChildParameter).ChildExecution(Run).ShouldBe(Run);
        ((IParameter)Adapting.ChildParameter).ChildExecution(Run).ShouldBe(Inner);
    }

    [Fact]
    public void AForwardedChild_IsAskedAboutTheExecutionItsParameterStates()
    {
        Run.Supports(new Adapting(ForInner)).ShouldBeTrue();
        Run.Supports(new Adapting(ForRun)).ShouldBeFalse();
    }

    // Everything below a forward belongs to the inner execution.
    [Fact]
    public void AForwardReachesEverythingBelowIt()
    {
        Run.Supports(new Adapting(new Passing(ForInner))).ShouldBeTrue();
        Run.Supports(new Adapting(new Passing(ForRun))).ShouldBeFalse();
    }

    [Fact]
    public void Validation_ReportsAForwardedChildAgainstTheExecutionItsParameterStates()
    {
        var report = SearchConfigurationValidation.Validate(new Adapting(ForRun), RunProblem, Run);

        var diagnostic = report.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Code.ShouldBe(ValidationCodes.UnsupportedExecution);
        diagnostic.Path.ShouldBe(nameof(Adapting.Child));
        diagnostic.Message.ShouldEndWith($"an execution over {Inner}.");
    }

    [Fact]
    public void Validation_DoesNotReportAForwardedChildThatSupportsItsExecution()
    {
        SearchConfigurationValidation.Validate(new Adapting(ForInner), RunProblem, Run).IsValid.ShouldBeTrue();
    }

    // Every level holds the level below twice, so 64 levels have 2^64 paths. The probe throws on the second question.
    [Fact]
    public void AChildSharedOverManyLevels_IsAskedOnce()
    {
        IConfigurationNode shared = new Passing(ForRun);
        for (var level = 0; level < 64; level++)
            shared = new AskedOnce([shared, shared], new Questions());

        Run.Supports(shared).ShouldBeTrue();
    }

    // The same child runs under the owner's execution and under another one, and supports only one of them.
    [Fact]
    public void ASharedChild_IsAskedForEachExecution()
    {
        var forRun = new Passing(ForRun);
        var forInner = new Passing(ForInner);

        Run.Supports(new Several([forRun, new Adapting(forRun)])).ShouldBeFalse();
        Run.Supports(new Several([new Adapting(forInner), forInner])).ShouldBeFalse();
        Run.Supports(new Several([forRun, new Adapting(forInner), forRun])).ShouldBeTrue();
    }

    // Equal configurations are different places, and what one of them answers says nothing about the other.
    [Fact]
    public void AnEqualChild_IsAskedItself()
    {
        var supported = new EqualToAll(new Passing(ForRun));
        var unsupported = new EqualToAll(new Passing(ForInner));

        Run.Supports(new Several([supported, unsupported])).ShouldBeFalse();
    }

    [Fact]
    public void AReferenceListEntry_IsNotAsked()
    {
        Run.Supports(new Naming([ForInner])).ShouldBeTrue();
    }

    // A meta-optimization candidate can be a configuration, and it is still data to the creator holding it.
    [Fact]
    public void APredefinedCandidateThatIsAConfiguration_IsNotAChild()
    {
        var candidate = new CreatorFor<InnerSpace>();
        var creator = new CandidateCreator();
        var source = new PredefinedCandidatesCreator<CreatorFor<InnerSpace>>([candidate], creator);
        var execution = ExecutionSignature.For<CandidateSpace, IProblem<CreatorFor<InnerSpace>, CandidateSpace>, ISearchState>();

        source.GetParameters().SelectMany(parameter => parameter.GetChildren(source)).ShouldBe([creator]);
        // The candidate is written for another search space, so asking it would answer no.
        execution.Supports(candidate).ShouldBeFalse();
        execution.Supports(source).ShouldBeTrue();
        var parameter = PredefinedCandidatesCreator<CreatorFor<InnerSpace>>.PredefinedCandidatesParameter;
        parameter.Get(source).ShouldBe(source.PredefinedCandidates);
        parameter.With(source, []).PredefinedCandidates.ShouldBeEmpty();
    }

    // A single value typed by a type parameter has no list to tell it apart from a child.
    [Fact]
    public void ASettingThatIsAConfiguration_IsNotAsked()
    {
        Run.Supports(new StoppingAt<IConfigurationNode>(ForInner)).ShouldBeTrue();
    }

    [Fact]
    public void AResolveFailingOnAChild_NamesTheChild()
    {
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, RunSpace, IProblem<int, RunSpace>>(FuncProblem.Create(static (int x) => x, new RunSpace(), SingleObjective.Minimize));

        var message = Should.Throw<InvalidOperationException>(() => scope.Resolve(new EliteSelector<int>(new SelectorFor<InnerSpace>()))).Message;

        message.ShouldContain("SelectorFor");
        message.ShouldContain(nameof(EliteSelector<>.SelectorForRemaining));
    }

    [Fact]
    public void AResolveFailingOnTheOperatorItself_NamesWhatItIsWrittenFor()
    {
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, RunSpace, IProblem<int, RunSpace>>(FuncProblem.Create(static (int x) => x, new RunSpace(), SingleObjective.Minimize));

        var message = Should.Throw<InvalidOperationException>(() => scope.Resolve(ForInner)).Message;

        message.ShouldContain($"is written for {nameof(InnerSpace)}");
        message.ShouldContain(nameof(RunSpace));
    }

    [Fact]
    public void AnUndeclaredChild_IsNotAsked()
    {
        Run.Supports(new Undeclared(ForInner)).ShouldBeTrue();
    }

    [Fact]
    public void AFixedSignatureParent_RejectsASubclassOnlyChildBeforeConstruction()
    {
        var problem = new SubProblem();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, RunSpace, SubProblem>(problem);
        var probe = new ConstructionProbe();
        var child = new ProbedEvaluator<SubProblem>(probe);
        var parent = new FixedParent<BaseProblem>(child, probe);

        var exception = Should.Throw<InvalidOperationException>(() => scope.Resolve(parent));
        exception.Message.ShouldContain(nameof(FixedParent<BaseProblem>.Child));
        scope.TryResolve(parent, out var rejected, out var reason).ShouldBeFalse();
        rejected.ShouldBeNull();
        reason.ShouldContain(nameof(FixedParent<BaseProblem>.Child));
        reason.ShouldContain(nameof(BaseProblem));
        probe.Constructions.ShouldBe(0);

        var report = SearchConfigurationValidation.Validate(parent, problem,
            ExecutionSignature.For<RunSpace, SubProblem, ISearchState>());
        var diagnostic = report.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe(nameof(FixedParent<BaseProblem>.Child));
        diagnostic.Message.ShouldEndWith($"an execution over {ExecutionSignature.For<RunSpace, BaseProblem, ISearchState>()}.");

        scope.Resolve(child).Evaluate([7], RandomNumberGenerator.Create(1)).ShouldBe([new ObjectiveVector(7)]);
        probe.Constructions.ShouldBe(1);
    }

    [Fact]
    public void AFixedSignatureParent_ResolvesAndRunsWithAMatchingSubclassChild()
    {
        var problem = new SubProblem();
        var probe = new ConstructionProbe();
        var parent = new FixedParent<SubProblem>(new ProbedEvaluator<SubProblem>(probe), probe);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, RunSpace, SubProblem>(problem);

        scope.Resolve(parent).Evaluate([7], RandomNumberGenerator.Create(1)).ShouldBe([new ObjectiveVector(7)]);
        probe.Constructions.ShouldBe(2);
    }

    [Fact]
    public void AFixedSignatureParent_ResolvesAChildWrittenForAWiderProblem()
    {
        var problem = new SubProblem();
        var probe = new ConstructionProbe();
        var parent = new FixedParent<SubProblem>(new ProbedEvaluator<BaseProblem>(probe), probe);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, RunSpace, SubProblem>(problem);

        scope.Resolve(parent).Evaluate([7], RandomNumberGenerator.Create(1)).ShouldBe([new ObjectiveVector(7)]);
        probe.Constructions.ShouldBe(2);
    }

    private sealed class RunSpace : ISearchSpace<int>
    {
        public bool Contains(int candidate) => true;
    }

    private sealed class InnerSpace : ISearchSpace<int>
    {
        public bool Contains(int candidate) => true;
    }

    private sealed class CandidateSpace : ISearchSpace<CreatorFor<InnerSpace>>
    {
        public bool Contains(CreatorFor<InnerSpace> candidate) => true;
    }

    private sealed record CreatorFor<TSearchSpace> : StatelessCreator<int, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random, TSearchSpace searchSpace) => new int[count];
    }

    private sealed record CandidateCreator : StatelessCreator<CreatorFor<InnerSpace>>
    {
        public override IReadOnlyList<CreatorFor<InnerSpace>> Create(int count, IRandomNumberGenerator random) => new CreatorFor<InnerSpace>[count];
    }

    private sealed record SelectorFor<TSearchSpace> : StatelessSelector<int, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, TSearchSpace searchSpace) =>
            population;
    }

    private class BaseProblem : IProblem<int, RunSpace>
    {
        public RunSpace SearchSpace { get; } = new();
        public ObjectiveDirections Objective => SingleObjective.Minimize;
        public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default) =>
            candidates.Select(candidate => new ObjectiveVector(candidate)).ToArray();
    }

    private sealed class SubProblem : BaseProblem;

    private sealed class ConstructionProbe
    {
        public int Constructions { get; set; }
    }

    private sealed record FixedParent<TProblem>(IOperator<Evaluation, int> Child, ConstructionProbe Probe)
        : Evaluator<int, RunSpace, TProblem> where TProblem : BaseProblem
    {
        public static Parameter<FixedParent<TProblem>, IOperator<Evaluation, int>> ChildParameter { get; } =
            new(nameof(Child), static parent => parent.Child, static (parent, value) => parent with { Child = value });

        public override IReadOnlyList<IParameter> GetParameters() => [ChildParameter];

        protected override IEvaluationExecutor<int> CreateExecutor<TSearchState>(ResolutionScope<int, RunSpace, TProblem, TSearchState> scope)
        {
            Probe.Constructions++;
            return scope.Resolve(Child);
        }
    }

    private sealed record ProbedEvaluator<TProblem>(ConstructionProbe Probe) : Evaluator<int, RunSpace, TProblem>
        where TProblem : BaseProblem
    {
        protected override IEvaluationExecutor<int> CreateExecutor<TSearchState>(ResolutionScope<int, RunSpace, TProblem, TSearchState> scope)
        {
            Probe.Constructions++;
            return new Executor(scope.Problem);
        }

        private sealed class Executor(TProblem boundProblem) : EvaluationExecutor<int>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random) =>
                boundProblem.Evaluate(candidates, random);
        }
    }

    private sealed record Passing(IConfigurationNode Child) : IConfigurationNode
    {
        public static Parameter<Passing, IConfigurationNode> ChildParameter { get; } =
            new(nameof(Child), static passing => passing.Child, static (passing, value) => passing with { Child = value });

        public IReadOnlyList<IParameter> GetParameters() => [ChildParameter];
    }

    private sealed record Adapting(IConfigurationNode Child) : IConfigurationNode
    {
        public static Parameter<Adapting, IConfigurationNode> ChildParameter { get; } =
            new(nameof(Child), static adapting => adapting.Child, static (adapting, value) => adapting with { Child = value })
            {
                ChildExecution = static _ => Inner
            };

        public IReadOnlyList<IParameter> GetParameters() => [ChildParameter];
    }

    private sealed record Several(ValueArray<IConfigurationNode> Children) : IConfigurationNode
    {
        public static ListParameter<Several, IConfigurationNode> ChildrenParameter { get; } =
            new(nameof(Children), static several => several.Children,
                static (several, value) => several with { Children = value.ToValueArray() });

        public IReadOnlyList<IParameter> GetParameters() => [ChildrenParameter];
    }

    private sealed class Questions
    {
        public int Count { get; set; }
    }

    private sealed record AskedOnce(ValueArray<IConfigurationNode> Children, Questions Questions) : IConfigurationNode
    {
        public static ListParameter<AskedOnce, IConfigurationNode> ChildrenParameter { get; } =
            new(nameof(Children), static node => node.Children, static (node, value) => node with { Children = value.ToValueArray() });

        public IReadOnlyList<IParameter> GetParameters() => [ChildrenParameter];

        public bool Supports(ExecutionSignature execution)
        {
            Questions.Count++;
            if (Questions.Count > 1)
                throw new InvalidOperationException("This configuration was asked twice about one execution.");
            return true;
        }
    }

    private sealed record EqualToAll(IConfigurationNode Child) : IConfigurationNode
    {
        public static Parameter<EqualToAll, IConfigurationNode> ChildParameter { get; } =
            new(nameof(Child), static node => node.Child, static (node, value) => node with { Child = value });

        public IReadOnlyList<IParameter> GetParameters() => [ChildParameter];

        public bool Equals(EqualToAll? other) => other is not null;

        public override int GetHashCode() => 0;
    }

    private sealed record Naming(ValueArray<IConfigurationNode> Targets) : IConfigurationNode
    {
        public static ReferenceListParameter<Naming> TargetsParameter { get; } =
            new(nameof(Targets), static naming => naming.Targets, static (naming, value) => naming with { Targets = value.ToValueArray() });

        public IReadOnlyList<IParameter> GetParameters() => [TargetsParameter];
    }

    private sealed record Undeclared(IConfigurationNode Child) : IConfigurationNode;

    private sealed record StoppingAt<TCandidate>(TCandidate Target) : IConfigurationNode
    {
        public static SettingParameter<StoppingAt<TCandidate>, TCandidate> TargetParameter { get; } =
            new(nameof(Target), static stopping => stopping.Target, static (stopping, value) => stopping with { Target = value });

        public IReadOnlyList<IParameter> GetParameters() => [TargetParameter];
    }
}
