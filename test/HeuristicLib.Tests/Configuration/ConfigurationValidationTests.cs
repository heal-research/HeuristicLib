using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Configuration;

// When a configuration's own checks run, what they know about the run, and how they are reported.
public class ConfigurationValidationTests
{
    private static readonly FuncProblem<int, AnySpace> Problem = FuncProblem.Create(static (int x) => x, new AnySpace(), SingleObjective.Minimize);
    private static readonly FuncProblem<int, AnySpace> WithoutTotalOrder = FuncProblem.Create(static (int x) => x, new AnySpace(), MultiObjective.Minimize(2));
    private static readonly ExecutionSignature Execution = ExecutionSignature.For<AnySpace, FuncProblem<int, AnySpace>, ISearchState>();

    [Fact]
    public void AFailedCheck_NamesTheParameterByItsPathAndStatesTheValue()
    {
        var configuration = new FirstOf(new Limited(5), new Limited(-1));

        var diagnostic = SearchConfigurationValidation.Validate(configuration, Problem, Execution).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Code.ShouldBe(ValidationCodes.InvalidSetting);
        diagnostic.Location.Segments.ShouldBe([
            new ValidationSegment.Name("ChildOperators"), new ValidationSegment.Index(1), new ValidationSegment.Name("Limit")]);
        diagnostic.Path.ShouldBe("ChildOperators[1].Limit");
        diagnostic.Message.ShouldBe("must not be negative, but is -1");
        // The path addresses the setting, so it can be used to correct it.
        SearchConfigurationValidation.Validate(configuration.WithParameterValue(diagnostic.Path, 0), Problem, Execution).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void TheValidatedConfigurationItself_HasAnEmptyPath()
    {
        var diagnostic = SearchConfigurationValidation.Validate(new NeedsTotalOrder(), WithoutTotalOrder, Execution).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Code.ShouldBe(ValidationCodes.InvalidConfiguration);
        diagnostic.Location.Segments.ShouldBeEmpty();
        diagnostic.Path.ShouldBeEmpty();
        diagnostic.ToString().ShouldStartWith(nameof(NeedsTotalOrder));
    }

    // A client can act on a code a check supplies. The finding keeps its location below the validated configuration.
    [Fact]
    public void ACheckOfYourOwn_ReportsItsCodesWhereTheConfigurationIsHeld()
    {
        var configuration = new FirstOf(new Limited(5), new Bounded(-1));

        SearchConfigurationValidation.Validate(configuration, Problem, Execution).Diagnostics
            .Select(diagnostic => (diagnostic.Code, diagnostic.Path, diagnostic.Message))
            .ShouldBe([
                ("bounded.negative-limit", "ChildOperators[1].Limit", "must not be negative, but is -1"),
                ("bounded.no-room", "ChildOperators[1]", "Bounded needs room below its limit")
            ]);
    }

    [Fact]
    public void ASharedConfiguration_IsReportedOnce()
    {
        var shared = new Limited(-1);

        SearchConfigurationValidation.Validate(new FirstOf(shared, shared), Problem, Execution).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("ChildOperators[0].Limit");
    }

    [Fact]
    public void AReport_ListsAThousandFindingsAndCountsTheOthers()
    {
        var configuration = new FirstOf([.. Enumerable.Range(0, 1_003).Select(_ => new Limited(-1))]);

        var diagnostics = SearchConfigurationValidation.Validate(configuration, Problem, Execution).Diagnostics;

        diagnostics.Count.ShouldBe(1_001);
        diagnostics[999].Path.ShouldBe("ChildOperators[999].Limit");
        diagnostics[1_000].ShouldBe(new ValidationDiagnostic(ValidationCodes.OmittedFindings, ValidationLocation.Empty,
            "The report is too long. Findings left out: 3."));
    }

    [Fact]
    public void ValidatingAgainstASearchSpaceAlone_SkipsTheChecksThatNeedTheProblem()
    {
        var seen = new Seen();

        SearchConfigurationValidation.Validate(new FirstOf(new NeedsTotalOrder(), new Recording(seen)), Problem.SearchSpace).IsValid.ShouldBeTrue();

        seen.Contexts.ShouldBe([(null, Problem.SearchSpace)]);
    }

    // The owner only creates the other problem during the run, so nothing the run knows applies to the child.
    [Fact]
    public void AChildOnAnotherProblem_IsCheckedWithoutTheRunsProblemAndAgainWhenItIsBuilt()
    {
        var seen = new Seen();
        var configuration = new OnAnotherProblem(new FirstOf(new Recording(seen), new Limited(-1)));

        var diagnostic = SearchConfigurationValidation.Validate(configuration, Problem, Execution).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("Child.ChildOperators[1].Limit");
        seen.Contexts.ShouldBe([(null, null)]);

        ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, AnySpace, FuncProblem<int, AnySpace>>(Problem).Resolve(new OnAnotherProblem(new Recording(seen)));
        seen.Contexts[^1].ShouldBe((WithoutTotalOrder, WithoutTotalOrder.SearchSpace));
    }

    [Fact]
    public void AnObjectiveCheckOfAChildOnAnotherProblem_FailsWhenTheChildIsBuilt()
    {
        var configuration = new OnAnotherProblem(new NeedsTotalOrder());
        SearchConfigurationValidation.Validate(configuration, Problem, Execution).IsValid.ShouldBeTrue();

        Should.Throw<InvalidOperationException>(() => ResolutionScope.Create().For<int, AnySpace, FuncProblem<int, AnySpace>>(Problem).Resolve(configuration))
            .Message.ShouldStartWith($"{nameof(NeedsTotalOrder)} cannot run");
    }

    // The contract contradicts the run's search space, which the child never sees.
    [Fact]
    public void AnInvariantContract_IsNotHeldAgainstTheSearchSpaceOfAnotherProblem()
    {
        var space = new BoundedRealVectorSearchSpace(2, -1, 1);
        var creator = new UniformDistributedCreator(new BoundedRealVectorSearchSpace(2, -5, 5));
        SearchConfigurationValidation.Validate(creator, space).IsValid.ShouldBeFalse();

        SearchConfigurationValidation.Validate(new CreatorOnAnotherProblem(creator), space).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AConfigurationOnBothProblems_IsCheckedOnceAgainstTheRunsProblem()
    {
        var seen = new Seen();
        var shared = new Recording(seen);

        SearchConfigurationValidation.Validate(new FirstOf(new OnAnotherProblem(shared), shared), Problem, Execution);

        seen.Contexts.ShouldBe([(Problem, Problem.SearchSpace)]);
    }

    // Sharing names a configuration that runs elsewhere, so only the place that holds it says which problem it runs on.
    [Fact]
    public void ASharedEntry_IsCheckedWhereTheGraphHoldsIt()
    {
        var seen = new Seen();
        var shared = new FirstOf(new Recording(seen), new Limited(-1));
        var algorithm = new AdditiveStepAlgorithm(1) { Evaluator = new OnAnotherProblem(shared) }.Sharing(shared);

        var diagnostic = algorithm.Validate(Problem).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("ChildAlgorithm.Evaluator.Child.ChildOperators[1].Limit");
        seen.Contexts.ShouldBe([(null, null)]);
        algorithm.GetParameterValue(diagnostic.Path).ShouldBe(-1);
    }

    [Fact]
    public void Resolution_RejectsBeforeBuildingAndLeavesTheScopeUsable()
    {
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, AnySpace, FuncProblem<int, AnySpace>>(Problem);
        var constructions = new Tally();
        var rejected = new Limited(-1) { Constructions = constructions };

        scope.TryResolve(rejected, out var executor, out var reason).ShouldBeFalse();

        executor.ShouldBeNull();
        reason.ShouldContain("Limit: must not be negative, but is -1");
        constructions.Count.ShouldBe(0);
        scope.Resolve(rejected with { Limit = 0 }).ShouldNotBeNull();
        constructions.Count.ShouldBe(1);
    }

    [Fact]
    public void AConfigurationThatIsAlreadyBuilt_IsNotCheckedAgain()
    {
        var seen = new Seen();
        var recording = new Recording(seen);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, AnySpace, FuncProblem<int, AnySpace>>(Problem);

        scope.Resolve(recording);
        scope.Resolve(recording);

        seen.Contexts.ShouldHaveSingleItem();
    }

    [Fact]
    public void AConsumerDefinedRole_IsCheckedByValidationAndResolution()
    {
        var schedule = new Schedule(0);

        SearchConfigurationValidation.Validate(new Scheduled(schedule), Problem, Execution).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Schedule.Steps");
        Should.Throw<InvalidOperationException>(() => ResolutionScope.Create().Resolve(schedule)).Message.ShouldContain("Steps: must be positive, but is 0");
        ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve(schedule with { Steps = 1 }).ShouldNotBeNull();
    }

    [Fact]
    public void ARunResult_IsCheckedWhenItIsRead()
    {
        Should.Throw<InvalidOperationException>(() => ResolutionScope.Create().Results.Result(new InvalidResult())).Message.ShouldContain("is never valid");
    }

    // A cycle builds its stages during the run, so only the walk sees the second stage up front.
    [Fact]
    public void ADeferredStage_IsRejectedBeforeTheRunStartsUnlessValidationIsSkipped()
    {
        var evaluated = new Tally();
        var problem = FuncProblem.Create((int x) => { evaluated.Count++; return x; }, new AnySpace(), SingleObjective.Minimize);
        var valid = new AdditiveStepAlgorithm(1);
        var cycle = CycleAlgorithm.Create(valid, valid with { Evaluator = new ProblemEvaluator<int>().AsRepeated(0) }) with { MaximumCycles = 1 };

        Should.Throw<InvalidOperationException>(() => cycle.CreateRun(problem, RandomNumberGenerator.Create(1)))
            .Message.ShouldContain("Algorithms[1].Evaluator.Repetitions: must be positive, but is 0");
        evaluated.Count.ShouldBe(0);

        Should.Throw<InvalidOperationException>(() => cycle.RunToCompletion(problem, RandomNumberGenerator.Create(1), validate: false, cancellationToken: TestContext.Current.CancellationToken))
            .Message.ShouldContain("Repetitions: must be positive, but is 0");
        evaluated.Count.ShouldBe(1);
    }

    private sealed class AnySpace : ISearchSpace<int>
    {
        public bool Contains(int candidate) => true;
    }

    private sealed class Tally
    {
        public int Count { get; set; }
    }

    private sealed class Seen
    {
        public List<(IProblem?, ISearchSpace?)> Contexts { get; } = [];
    }

    private abstract record Forwarding : Operator<Evaluation, int>
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            return scope.Resolve(new ProblemEvaluator<int>());
        }
    }

    private sealed record Limited(int Limit) : Forwarding
    {
        public Tally Constructions { get; init; } = new();

        public static Parameter<Limited, int> LimitParameter { get; } =
            new(nameof(Limit), static limited => limited.Limit, static (limited, value) => limited with { Limit = value });

        public override IReadOnlyList<IParameter> GetParameters() => [LimitParameter];

        protected override void Validate(ValidationContext context) => context.Require(Limit >= 0, LimitParameter, "must not be negative");

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            Constructions.Count++;
            return base.CreateExecutor(scope);
        }
    }

    private sealed record Bounded(int Limit) : Forwarding
    {
        public static Parameter<Bounded, int> LimitParameter { get; } =
            new(nameof(Limit), static bounded => bounded.Limit, static (bounded, value) => bounded with { Limit = value });

        public override IReadOnlyList<IParameter> GetParameters() => [LimitParameter];

        protected override void Validate(ValidationContext context)
        {
            context.Require(Limit >= 0, LimitParameter, "must not be negative", code: "bounded.negative-limit");
            context.Require(Limit > 0, "needs room below its limit", code: "bounded.no-room");
        }
    }

    private sealed record NeedsTotalOrder : Forwarding
    {
        protected override void Validate(ValidationContext context) => context.RequireTotalOrder();
    }

    private sealed record Recording(Seen Seen) : Forwarding
    {
        protected override void Validate(ValidationContext context) => Seen.Contexts.Add((context.Problem, context.SearchSpace));
    }

    private sealed record FirstOf : MultiOperator<Evaluation, int>
    {
        public FirstOf(params IReadOnlyList<IOperator<Evaluation, int>> children)
            : base(children)
        {
        }

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            return scope.Resolve(ChildOperators[0]);
        }
    }

    private sealed record OnAnotherProblem(IOperator<Evaluation, int> Child) : Operator<Evaluation, int>
    {
        // The other problem has the types of the run, so only the stated execution tells validation that it is another one.
        public static Parameter<OnAnotherProblem, IOperator<Evaluation, int>> ChildParameter { get; } =
            new(nameof(Child), static owner => owner.Child, static (owner, value) => owner with { Child = value }) { ChildExecution = static execution => execution };

        public override IReadOnlyList<IParameter> GetParameters() => [ChildParameter];

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            return scope.For<int, AnySpace, FuncProblem<int, AnySpace>>(WithoutTotalOrder).Resolve(Child);
        }
    }

    private sealed record CreatorOnAnotherProblem(IOperator<Creation, RealVector> Child) : IConfigurationNode
    {
        public static Parameter<CreatorOnAnotherProblem, IOperator<Creation, RealVector>> ChildParameter { get; } =
            new(nameof(Child), static owner => owner.Child, static (owner, value) => owner with { Child = value }) { ChildExecution = static execution => execution };

        public IReadOnlyList<IParameter> GetParameters() => [ChildParameter];
    }

    private sealed record Scheduled(Schedule Schedule) : Forwarding
    {
        public static Parameter<Scheduled, Schedule> ScheduleParameter { get; } =
            new(nameof(Schedule), static owner => owner.Schedule, static (owner, value) => owner with { Schedule = value });

        public override IReadOnlyList<IParameter> GetParameters() => [ScheduleParameter];
    }

    private sealed record Schedule(int Steps) : IConfigurationNode<ScheduleExecutor>
    {
        public static Parameter<Schedule, int> StepsParameter { get; } =
            new(nameof(Steps), static schedule => schedule.Steps, static (schedule, value) => schedule with { Steps = value });

        public IReadOnlyList<IParameter> GetParameters() => [StepsParameter];

        public void Validate(ValidationContext context) => context.Require(Steps > 0, StepsParameter, "must be positive");

        public ScheduleExecutor CreateExecutionNode(ResolutionScope scope) => new();
    }

    private sealed class ScheduleExecutor : IExecutor;

    private sealed record InvalidResult : IConfigurationNode<CountAccumulator>
    {
        public void Validate(ValidationContext context) => context.Require(false, "is never valid");

        public CountAccumulator CreateExecutionNode(ResolutionScope scope) => new();
    }
}
