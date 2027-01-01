using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Selection;

public sealed class PointSelectionTests
{
    // In preorder: + * x y log z
    private static readonly ExpressionTree Formula = ((Variable("x") * Variable("y")) + Log(Variable("z"))).Build();
    private static readonly IReadOnlyList<ExpressionPoint> Points = [.. Formula.RootPoint.TraversePreOrder()];

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.5, 3)]
    [InlineData(0.99, 5)]
    public void Uniform_GivesEveryCandidateTheSameShareOfTheDraw(double draw, int expected)
    {
        PointSelection.Uniform.Select(new SequenceRandomNumberGenerator(draw), Points, destination: null).ShouldBe(expected);
    }

    // probability: an operation for a draw below it, and never for NaN
    [Theory]
    [InlineData(0.5, 0.49999999999999994, 0)]
    [InlineData(0.5, 0.5, 2)]
    [InlineData(double.NaN, 0.0, 2)]
    [InlineData(1.0, 0.99, 0)]
    public void PreferInternalNodes_DrawsOnceForAllCandidates(double probability, double draw, int expected)
    {
        var random = new SequenceRandomNumberGenerator(draw, 0.0, 0.625);

        PointSelection.PreferInternalNodes(probability).Select(random, Points, destination: null).ShouldBe(expected);

        random.NextDouble().ShouldBe(0.625);
    }

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(0.99, 4)]
    public void ThenPrefer_DecidesAmongWhatTheFirstPreferenceLeaves(double draw, int expected)
    {
        var selection = PointSelection.Prefer(new PreferDepth(1)).ThenPrefer(new PreferLeaves());

        // Only the multiplication and the logarithm have the depth 1, and neither is a leaf. So both stay.
        selection.Select(new SequenceRandomNumberGenerator(draw), Points, destination: null).ShouldBe(expected);
    }

    [Fact]
    public void TheOrderOfPreferences_Matters()
    {
        var selection = PointSelection.Prefer(new PreferLeaves()).ThenPrefer(new PreferDepth(1));

        // No leaf has the depth 1, so all leaves stay.
        selection.Select(new SequenceRandomNumberGenerator(0.0), Points, destination: null).ShouldBe(2);
    }

    [Fact]
    public void AChain_CanContinueInTwoWays()
    {
        var leaves = PointSelection.Prefer(new PreferLeaves());
        var deepest = leaves.ThenSelectWith(new TakeLast());

        leaves.Select(new SequenceRandomNumberGenerator(0.0), Points, destination: null).ShouldBe(2);
        deepest.Select(new SequenceRandomNumberGenerator(), Points, destination: null).ShouldBe(5);
    }

    [Fact]
    public void AnOwnSelector_ReturnsAPositionAmongTheRemainingCandidates()
    {
        var selector = new TakeLast();
        var selection = PointSelection.Prefer(new PreferDepth(1)).ThenSelectWith(selector);

        selection.Select(new SequenceRandomNumberGenerator(), Points, destination: null).ShouldBe(4);
        selector.LastCount.ShouldBe(2);
    }

    [Fact]
    public void ABuiltInSelection_CanMakeTheFinalChoice()
    {
        var selection = PointSelection.Prefer(new PreferDepth(2)).ThenSelectWith(PointSelection.PreferInternalNodes(1.0));

        // Only leaves have the depth 2, so the preferred operations do not exist.
        selection.Select(new SequenceRandomNumberGenerator(0.0, 0.5), Points, destination: null).ShouldBe(3);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public void APositionOutsideOfTheList_IsAnErrorThatNamesTheSelector(int position)
    {
        var random = RandomNumberGenerator.Create(1);
        var selector = new TakeFixed(position);
        var space = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Multiplication, Symbols.Logarithm, Symbols.Variable(["x", "y", "z"])]);

        Should.Throw<InvalidOperationException>(() => PointSelection.Uniform.ThenSelectWith(selector).Select(random, Points, destination: null)).Message.ShouldContain(nameof(TakeFixed));
        Should.Throw<InvalidOperationException>(() => SubtreeMutator.Mutate(Formula, random, space, pointSelection: selector)).Message.ShouldContain(nameof(TakeFixed));
        Should.Throw<InvalidOperationException>(() => SubtreeCrossover.Cross(Formula, Formula, random, space, selector)).Message.ShouldContain(nameof(TakeFixed));
    }

    [Fact]
    public void WithoutCandidates_NothingCanBeSelected()
    {
        Should.Throw<ArgumentException>(() => PointSelection.Uniform.Select(RandomNumberGenerator.Create(1), [], destination: null));
    }

    [Fact]
    public void Crossover_OffersAllPlacesAndThenOnlyFittingDonors()
    {
        var space = new ExpressionTreeSearchSpace(7, 3, [Symbols.Addition, Symbols.Multiplication, Symbols.Logarithm, Symbols.Variable(["x", "y", "z"])]);
        var destinations = new RecordCandidates(2);
        var donors = new RecordCandidates(1);

        var child = SubtreeCrossover.Cross(Formula, Formula, RandomNumberGenerator.Create(1), space, destinations, donors);

        destinations.Seen.ShouldBe(["((x * y) + log(z))", "(x * y)", "x", "y", "log(z)", "z"]);
        destinations.Destination.ShouldBeNull();
        donors.Seen.ShouldBe(["x", "y", "z"]);
        donors.Destination!.Node.ShouldBeSameAs(Points[2].Node);
        child.ToInfixString().ShouldBe("((y * y) + log(z))");
    }

    // The columns give the formulas types, so the search for donors goes another way.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Crossover_OffersEachDonorBeforeItsChildren(bool hasTypes)
    {
        var inputs = hasTypes ? new DataSchema([new("x"), new("y"), new("z"), new("isHot", DType.Boolean)]) : null;
        string[] names = hasTypes ? ["x", "y", "z", "isHot"] : ["x", "y", "z"];
        var space = new ExpressionTreeSearchSpace(20, 8, [Symbols.Addition, Symbols.Multiplication, Symbols.Logarithm, Symbols.Variable(names)], inputs);
        var donors = new RecordCandidates(0);

        SubtreeCrossover.Cross(Formula, Formula, RandomNumberGenerator.Create(1), space, new TakeFixed(0), donors);

        donors.Seen.ShouldBe(["((x * y) + log(z))", "(x * y)", "x", "y", "log(z)", "z"]);
    }

    [Fact]
    public void Crossover_ReturnsTheFirstParentWithoutAFittingDonor()
    {
        var space = new ExpressionTreeSearchSpace(6, 3, [Symbols.Addition, Symbols.Multiplication, Symbols.Logarithm, Symbols.Variable(["x", "b"])], new DataSchema([new("x"), new("b", DType.Boolean)]));
        var numbers = Log(Variable("x")).Build(space);
        var truth = Variable("b").Build(space);
        var donors = new RecordCandidates(0);

        SubtreeCrossover.Cross(numbers, truth, RandomNumberGenerator.Create(1), space, new TakeLast(), donors).ShouldBeSameAs(numbers);

        donors.Seen.ShouldBeEmpty();
    }

    private sealed record PreferDepth(int Depth) : IExpressionPointPreference
    {
        public void Rank(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities)
        {
            for (var i = 0; i < candidates.Count; i++)
                priorities[i] = candidates[i].Depth == Depth ? 1 : 0;
        }
    }

    private sealed record PreferLeaves : IExpressionPointPreference
    {
        // Negative numbers are smaller than the 0 at the start.
        public void Rank(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities)
        {
            for (var i = 0; i < candidates.Count; i++)
                priorities[i] = candidates[i].Node.Arity > 0 ? -1 : 0;
        }
    }

    private sealed class TakeLast : IExpressionPointSelector
    {
        internal int LastCount { get; private set; }

        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination)
        {
            LastCount = candidates.Count;
            return candidates.Count - 1;
        }
    }

    private sealed record TakeFixed(int Position) : IExpressionPointSelector
    {
        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination) => Position;
    }

    private sealed class RecordCandidates(int position) : IExpressionPointSelector
    {
        internal List<string> Seen { get; } = [];

        internal ExpressionPoint? Destination { get; private set; }

        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination)
        {
            Seen.AddRange(candidates.Select(candidate => candidate.ToExpression().ToInfixString()));
            Destination = destination;
            return position;
        }
    }
}
