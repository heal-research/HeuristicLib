using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public class ObjectiveProjectingSelectorTests
{
    // Candidate 1 is the best in objective 0 and candidate 3 the best in objective 1 when both are minimized.
    private static readonly EvaluatedCandidate<int>[] Population =
    [
        EvaluatedCandidate.From(1, new ObjectiveVector(1.0, 30.0)),
        EvaluatedCandidate.From(2, new ObjectiveVector(2.0, 20.0)),
        EvaluatedCandidate.From(3, new ObjectiveVector(3.0, 10.0))
    ];

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    public void Select_RanksByTheChosenObjectiveAndReturnsThePopulationMember(int objective, int expectedIndex)
    {
        var executor = Resolve(new BestSelector<int>().OnObjective(objective), MultiObjective.Minimize(2));

        var selected = executor.Select(Population, 1, RandomNumberGenerator.Create(1));

        selected.ShouldHaveSingleItem().ShouldBeSameAs(Population[expectedIndex]);
    }

    [Fact]
    public void Select_FollowsTheDirectionOfTheChosenObjective()
    {
        var executor = Resolve(ObjectiveProjectingSelector.Create(new BestSelector<int>(), objective: 1),
            MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize));

        var selected = executor.Select(Population, 1, RandomNumberGenerator.Create(1));

        selected.ShouldHaveSingleItem().ShouldBeSameAs(Population[0]);
    }

    // Windowing gives the worst candidate of a minimized objective no share, so every draw selects the other one.
    [Fact]
    public void Select_LetsProportionalSelectionServeSeveralObjectives()
    {
        EvaluatedCandidate<int>[] population =
        [
            EvaluatedCandidate.From(1, new ObjectiveVector(0.0, 5.0)),
            EvaluatedCandidate.From(2, new ObjectiveVector(1.0, 0.0))
        ];
        var executor = Resolve(new ProportionalSelector<int>().OnObjective(1), MultiObjective.Minimize(2));

        var selected = executor.Select(population, 4, RandomNumberGenerator.Create(1));

        selected.Count.ShouldBe(4);
        selected.ShouldAllBe(member => ReferenceEquals(member, population[1]));
    }

    [Fact]
    public void Select_TellsEqualPopulationMembersApart()
    {
        EvaluatedCandidate<int>[] population =
        [
            EvaluatedCandidate.From(1, new ObjectiveVector(1.0, 1.0)),
            EvaluatedCandidate.From(1, new ObjectiveVector(1.0, 1.0))
        ];
        var executor = Resolve(new PositionSelector(1).OnObjective(0), MultiObjective.Minimize(2));

        var selected = executor.Select(population, 1, RandomNumberGenerator.Create(1));

        selected.ShouldHaveSingleItem().ShouldBeSameAs(population[1]);
    }

    [Fact]
    public void Select_ReturnsThePopulationMemberForACopyTheSelectorReturns()
    {
        var executor = Resolve(new CopyingSelector().OnObjective(0), MultiObjective.Minimize(2));

        var selected = executor.Select(Population, 1, RandomNumberGenerator.Create(1));

        selected.ShouldHaveSingleItem().ShouldBeSameAs(Population[0]);
    }

    [Fact]
    public void Select_RejectsAMemberTheSelectorBuiltItself()
    {
        var executor = Resolve(new RebuildingSelector().OnObjective(0), MultiObjective.Minimize(2));

        Should.Throw<InvalidOperationException>(() => executor.Select(Population, 1, RandomNumberGenerator.Create(1)))
            .Message.ShouldContain("built itself");
    }

    // objective: rejected below 0; with a problem also from its number of objectives, here 2
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Validate_AcceptsAnObjectiveTheProblemHas(int objective)
    {
        ValidateOnProblem(new ProportionalSelector<int>().OnObjective(objective), MultiObjective.Minimize(2)).Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1, "negative")]
    [InlineData(2, "which is 2")]
    public void Validate_RejectsAnObjectiveTheProblemDoesNotHave(int objective, string expectedMessage)
    {
        var diagnostic = ValidateOnProblem(new ProportionalSelector<int>().OnObjective(objective), MultiObjective.Minimize(2)).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe(nameof(ObjectiveProjectingSelector<int>.Objective));
        diagnostic.Message.ShouldContain(expectedMessage);
    }

    // Without a problem the number of objectives is unknown, so only a negative index is rejected.
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(int.MaxValue, true)]
    public void Validate_WithoutAProblemRejectsOnlyANegativeObjective(int objective, bool valid)
    {
        SearchConfigurationValidation.Validate(new BestSelector<int>().OnObjective(objective), DummySearchSpace<int>.Instance).IsValid.ShouldBe(valid);
    }

    // The inner projection is checked without a problem, because it runs on the view of the outer one.
    [Fact]
    public void Validate_RejectsANegativeObjectiveOfANestedProjection()
    {
        var report = ValidateOnProblem(new BestSelector<int>().OnObjective(-1).OnObjective(0), MultiObjective.Minimize(2));

        report.Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Selector.Objective");
    }

    [Fact]
    public void Validate_ChecksTheSelectorAgainstTheSearchSpace()
    {
        var report = ValidateOnProblem(new SearchSpaceCheckingSelector().OnObjective(0), MultiObjective.Minimize(2));

        report.Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_RejectsAnObjectiveTheProblemDoesNotHave()
    {
        Should.Throw<InvalidOperationException>(() => Resolve(new BestSelector<int>().OnObjective(2), MultiObjective.Minimize(2)))
            .Message.ShouldContain("which is 2");
    }

    // The view of the problem is no FuncProblem and has no DummySearchSpace, which this selector is written for.
    [Fact]
    public void Validate_RejectsASelectorWrittenForASpecificProblemType()
    {
        var report = ValidateOnProblem(new FuncProblemSelector().OnObjective(0), MultiObjective.Minimize(2));

        var diagnostic = report.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe(nameof(ObjectiveProjectingSelector<int>.Selector));
        diagnostic.Message.ShouldContain(nameof(FuncProblemSelector));
    }

    private static ISelectionExecutor<int> Resolve(IOperator<Selection, int> selector, ObjectiveDirections objective)
    {
        return ResolutionScope.Create().Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(selector, CreateProblem(objective));
    }

    private static ValidationReport ValidateOnProblem(IOperator<Selection, int> selector, ObjectiveDirections objective)
    {
        return SearchConfigurationValidation.Validate(selector, CreateProblem(objective),
            ExecutionSignature.For<DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>());
    }

    // The selectors never evaluate, so the single value the function returns is not used.
    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem(ObjectiveDirections objective)
    {
        return FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, objective);
    }

    private sealed record PositionSelector(int Position) : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            return population.Skip(Position).Take(count).ToArray();
        }
    }

    private sealed record CopyingSelector : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            return population.Take(count).Select(member => member with { }).ToArray();
        }
    }

    private sealed record RebuildingSelector : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            return population.Take(count).Select(member => EvaluatedCandidate.From(member.Candidate, member.ObjectiveVector)).ToArray();
        }
    }

    // Reports itself unless validation hands it the search space, which the projecting selector forwards.
    private sealed record SearchSpaceCheckingSelector : StatelessSelector<int>
    {
        protected override void Validate(ValidationContext context)
        {
            base.Validate(context);
            context.Require(context.SearchSpace is DummySearchSpace<int>, "needs the search space of the problem");
        }

        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            return population.Take(count).ToArray();
        }
    }

    private sealed record FuncProblemSelector : StatelessSelector<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, FuncProblem<int, DummySearchSpace<int>> problem)
        {
            return population.Take(count).ToArray();
        }
    }
}
