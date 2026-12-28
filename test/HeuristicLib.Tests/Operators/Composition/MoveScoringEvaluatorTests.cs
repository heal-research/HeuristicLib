using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.Composition;

/// <summary>Scores that a user adds for moves the problem does not know.</summary>
public sealed class MoveScoringEvaluatorTests
{
    private static readonly BoolVector Current = new(true, false, true, false);

    // The weights 1, 2, 3 and 4 give 4. Flips give 3, 6, 1 and 8, and swaps with the last position give 7, 2 and 5.
    private static readonly WeightProblem Problem = new();

    private static readonly double[] FlipScores = [3, 6, 1, 8];

    private static Neighbors<BoolVector> Flips =>
        Neighbors.FromMoves(Current, Enumerable.Range(0, 4).Select(static position => new BitFlipMove(position)).ToArray());

    private static Neighbors<BoolVector> Shifts => Neighbors.FromMoves<BoolVector, ShiftMove>(Current, [new(1), new(2)]);

    [Fact]
    public void AddedScores_JoinThoseOfTheProblem()
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>().WithMoveScores(new ShiftScores()));

        Score(evaluator, Shifts).ShouldBe([6, 4]);
        Score(evaluator, Flips).ShouldBe(FlipScores);
        Score(evaluator, Neighbors.Mix(Current, [(Shifts, 1), (Flips, 0), (Neighbors.Unchanged(Current, 1), 0), (Shifts, 0)]))
            .ShouldBe([4, 3, 4, 6]);
        Score(evaluator, Shifts.Select([1])).ShouldBe([4]);
    }

    [Fact]
    public void TheLastAddedScores_ComeFirst()
    {
        var inner = new ProblemEvaluator<BoolVector>().WithMoveScores(new ConstantFlipScores(10));

        Score(Resolve(inner), Flips).ShouldBe([10, 10, 10, 10]);
        Score(Resolve(inner.WithMoveScores(new ConstantFlipScores(20))), Flips).ShouldBe([20, 20, 20, 20]);
    }

    // One object can score two kinds of moves, and each of them is added on its own.
    [Fact]
    public void OnlyTheNamedKindOfMove_IsAdded()
    {
        var both = new ShiftAndFlipScores();

        Score(Resolve(new ProblemEvaluator<BoolVector>().WithMoveScores<BoolVector, ShiftMove>(both)), Flips).ShouldBe(FlipScores);
        var twice = new ProblemEvaluator<BoolVector>()
            .WithMoveScores<BoolVector, ShiftMove>(both)
            .WithMoveScores<BoolVector, BitFlipMove>(both);
        Score(Resolve(twice), Flips).ShouldBe([0, 0, 0, 0]);
    }

    [Fact]
    public void AMoveWithoutScores_IsAnErrorOnlyOnceScoresAreAdded()
    {
        Resolve(new ProblemEvaluator<BoolVector>()).TryScore(Shifts, 4.0, Random).ShouldBeNull();

        var evaluator = Resolve(new ProblemEvaluator<BoolVector>().WithMoveScores(new ConstantFlipScores(10)));

        foreach (var neighbors in (Neighbors<BoolVector>[])[Shifts, Shifts.Take(0), Neighbors.Mix(Current, [(Flips, 0), (Shifts, 0)])])
        {
            var message = Should.Throw<InvalidOperationException>(() => evaluator.TryScore(neighbors, 4.0, Random)).Message;
            message.ShouldContain(nameof(ShiftMove));
            message.ShouldContain(nameof(WeightProblem));
        }
    }

    // Mutants without a move do not hide the missing scores of the moves next to them.
    [Fact]
    public void AMoveWithoutScores_IsAnErrorNextToFinishedMutants()
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>().WithMoveScores(new ConstantFlipScores(10)));
        var mutants = Neighbors.FromBuilt(Current, [new BoolVector(true, true, true, true)]);

        Should.Throw<InvalidOperationException>(() => evaluator.TryScore(Neighbors.Mix(Current, [(mutants, 0), (Shifts, 0)]), 4.0, Random));
        evaluator.TryScore(Neighbors.Mix(Current, [(mutants, 0), (Flips, 0)]), 4.0, Random).ShouldBeNull();
    }

    [Fact]
    public void NeighborsThatNeverHaveScores_AreEvaluatedInFull()
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>().WithMoveScores(new ShiftScores()));

        evaluator.TryScore(Neighbors.FromBuilt(Current, [Current]), 4.0, Random).ShouldBeNull();
        evaluator.TryScore(Neighbors.Unchanged(Current, 2), 4.0, Random).ShouldBeNull();
        evaluator.TryScore(Shifts, double.PositiveInfinity, Random).ShouldBeNull();
        evaluator.Evaluate([Current], Random).ShouldBe([4.0]);
        evaluator.EvaluateWithinLimit([Current], Random).ShouldBe([4.0]);
    }

    // The scores of the inner evaluator count for the outer one as well, also when the batch is evaluated in full.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScoresForSeveralMoves_LeaveOutTheSameNeighbors(bool shiftsInside)
    {
        IOperator<Evaluation, BoolVector> problemEvaluator = new ProblemEvaluator<BoolVector>();
        var evaluator = Resolve<IOperator<Evaluation, BoolVector>>(shiftsInside
            ? problemEvaluator.WithMoveScores(new ShiftScores()).WithMoveScores(new ReversalScores())
            : problemEvaluator.WithMoveScores(new ReversalScores()).WithMoveScores(new ShiftScores()));
        var mutants = Neighbors.FromBuilt(Current, [new BoolVector(true, true, true, true)]);
        var reversals = Neighbors.FromMoves<BoolVector, ReversalMove>(Current, [new()]);

        Score(evaluator, Neighbors.Mix(Current, [(Shifts, 0), (reversals, 0), (Flips, 0)])).ShouldBe([6, 6, 3]);
        evaluator.TryScore(Neighbors.Mix(Current, [(mutants, 0), (Shifts, 0), (reversals, 0)]), 4.0, Random).ShouldBeNull();
        evaluator.TryScore(Shifts, double.PositiveInfinity, Random).ShouldBeNull();
        evaluator.TryScore(reversals, double.NaN, Random).ShouldBeNull();
    }

    // The quality that reaches the problem decides whether there are scores, and scaling it back can exceed the largest number.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AQualityThatIsInfiniteForTheProblem_HasNoScores(bool scalesInside)
    {
        IOperator<Evaluation, BoolVector> problemEvaluator = new ProblemEvaluator<BoolVector>();
        var evaluator = Resolve<IOperator<Evaluation, BoolVector>>(scalesInside
            ? problemEvaluator.ScaledToBestKnown(2.0).WithMoveScores(new ShiftScores())
            : problemEvaluator.WithMoveScores(new ShiftScores()).ScaledToBestKnown(2.0));

        evaluator.TryScore(Shifts, 1e308, Random).ShouldBeNull();
    }

    // Scores behind an evaluator that passes none on are lost, whether they were added inside or outside of others.
    [Fact]
    public void AnEvaluatorBelowSeveralAddedScores_ThatPassesNoneOn_IsAnError()
    {
        var evaluator = RepeatingEvaluator.Create(new ProblemEvaluator<BoolVector>(), repetitions: 1)
            .WithMoveScores(new ShiftScores())
            .WithMoveScores(new ReversalScores());

        Should.Throw<InvalidOperationException>(() => Resolve(evaluator).TryScore(Shifts, 4.0, Random));
        Resolve(evaluator).TryScore(Shifts, double.PositiveInfinity, Random).ShouldBeNull();
    }

    [Fact]
    public void AnEvaluatorInsideThatPassesNoScoresOn_IsAnError()
    {
        IOperator<Evaluation, BoolVector> evaluator = new ProblemEvaluator<BoolVector>();

        var repeating = RepeatingEvaluator.Create(evaluator, repetitions: 1).WithMoveScores(new ShiftScores());
        Should.Throw<InvalidOperationException>(() => Resolve(repeating).TryScore(Shifts, 4.0, Random))
            .Message.ShouldContain(nameof(ShiftMove));
        Resolve(RepeatingEvaluator.Create(evaluator.WithMoveScores(new ShiftScores()), repetitions: 1))
            .TryScore(Shifts, 4.0, Random)
            .ShouldBeNull();
    }

    // An evaluator inside that never asks the batch hides neither a move without scores nor that the scores get lost, not even
    // when a limit outside asks about no neighbors.
    [Fact]
    public void AnEvaluatorInsideThatPassesNoScoresOn_HidesNoError()
    {
        var evaluator = RepeatingEvaluator.Create(new ProblemEvaluator<BoolVector>(), repetitions: 1)
            .WithMoveScores(new ConstantFlipScores(10));
        var mutants = Neighbors.FromBuilt(Current, [new BoolVector(true, true, true, true)]);

        Should.Throw<InvalidOperationException>(() => Resolve(evaluator)
            .TryScore(Neighbors.Mix(Current, [(mutants, 0), (Shifts, 0)]), 4.0, Random)).Message
            .ShouldContain(nameof(ShiftMove));
        Should.Throw<InvalidOperationException>(() => Resolve(evaluator.LimitEvaluations(1)).TryScore(Flips, 4.0, Random));
        Resolve(evaluator).TryScore(Neighbors.Mix(Current, [(mutants, 0), (Flips, 0)]), 4.0, Random).ShouldBeNull();
        Resolve(evaluator).TryScore(Flips, double.PositiveInfinity, Random).ShouldBeNull();
    }

    // A move without scores is an error at every quality, whether the scaling stands inside or outside.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScaledQualities_HideNoMoveWithoutScores(bool scalesInside)
    {
        IOperator<Evaluation, BoolVector> problemEvaluator = new ProblemEvaluator<BoolVector>();
        var evaluator = Resolve<IOperator<Evaluation, BoolVector>>(scalesInside
            ? problemEvaluator.ScaledToBestKnown(0.0).WithMoveScores(new ConstantFlipScores(10))
            : problemEvaluator.WithMoveScores(new ConstantFlipScores(10)).ScaledToBestKnown(0.0));

        Should.Throw<InvalidOperationException>(() => evaluator.TryScore(Shifts, double.PositiveInfinity, Random));
        evaluator.TryScore(Flips, double.PositiveInfinity, Random).ShouldBeNull();
        evaluator.TryScore(Flips, 0.0, Random).ShouldNotBeNull();
    }

    // The scores belong to the objective of the problem, so an evaluator that changes qualities changes them on either side.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScaledQualities_ScaleAddedScores(bool scalesInside)
    {
        IOperator<Evaluation, BoolVector> problemEvaluator = new ProblemEvaluator<BoolVector>();
        var evaluator = Resolve<IOperator<Evaluation, BoolVector>>(scalesInside
            ? problemEvaluator.ScaledToBestKnown(2.0).WithMoveScores(new ShiftScores())
            : problemEvaluator.WithMoveScores(new ShiftScores()).ScaledToBestKnown(2.0));
        var quality = evaluator.Evaluate([Current], Random)[0];

        var scores = evaluator.TryScore(Shifts, quality, Random).ShouldNotBeNull();

        scores.Zip(evaluator.Evaluate(Shifts.BuildAll(), Random))
            .ShouldAllBe(static pair => Math.Abs(pair.First[0] - pair.Second[0]) < 1e-12);
    }

    // A limit of four keeps one evaluation back, wherever it stands.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALimit_CountsAddedScores(bool limitsInside)
    {
        IOperator<Evaluation, BoolVector> problemEvaluator = new ProblemEvaluator<BoolVector>();
        var evaluator = Resolve<IOperator<Evaluation, BoolVector>>(limitsInside
            ? problemEvaluator.LimitEvaluations(4).WithMoveScores(new ShiftScores())
            : problemEvaluator.WithMoveScores(new ShiftScores()).LimitEvaluations(4));

        Score(evaluator, Shifts).Length.ShouldBe(2);
        Score(evaluator, Shifts).Length.ShouldBe(1);
        Score(evaluator, Shifts).ShouldBeEmpty();
        evaluator.EvaluateWithinLimit([Current], Random).Count.ShouldBe(1);
        Score(evaluator, Shifts).ShouldBeEmpty();
    }

    // A limit can leave nothing but unchanged neighbors of a batch, which have no scores on their own.
    [Theory]
    [InlineData(2, true)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(3, false)]
    public void ALimitThatLeavesOnlyUnchangedNeighbors_IsNoError(int limit, bool limitsInside)
    {
        IOperator<Evaluation, BoolVector> problemEvaluator = new ProblemEvaluator<BoolVector>();
        var unchanged = Neighbors.Unchanged(Current, 2);
        var neighbors = Neighbors.Mix(Current, [(unchanged, 0), (unchanged, 1), (Shifts, 0)]);
        var evaluator = Resolve<IOperator<Evaluation, BoolVector>>(limitsInside
            ? problemEvaluator.LimitEvaluations(limit).WithMoveScores(new ShiftScores()).WithMoveScores(new ReversalScores())
            : problemEvaluator.WithMoveScores(new ShiftScores()).WithMoveScores(new ReversalScores()).LimitEvaluations(limit));

        evaluator.TryScore(neighbors, 4.0, Random).ShouldBeNull();
    }

    // The inner limit asks about no neighbors of a selection that already has only unchanged ones.
    [Fact]
    public void ALimitBelowAnother_ThatLeavesOnlyUnchangedNeighbors_IsNoError()
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>()
            .LimitEvaluations(1)
            .LimitEvaluations(2)
            .WithMoveScores(new ShiftScores()));

        evaluator.TryScore(Neighbors.Mix(Current, [(Neighbors.Unchanged(Current, 1), 0), (Shifts, 0)]), 4.0, Random).ShouldBeNull();
        Should.Throw<InvalidOperationException>(() => evaluator.TryScore(new NeighborsWithoutScores(), 4.0, Random));
    }

    [Fact]
    public void EqualScores_GiveEqualConfigurations()
    {
        var evaluator = new ProblemEvaluator<BoolVector>().WithMoveScores(new ConstantFlipScores(10));

        evaluator.ShouldBe(new ProblemEvaluator<BoolVector>().WithMoveScores(new ConstantFlipScores(10)));
        evaluator.ShouldNotBe(new ProblemEvaluator<BoolVector>().WithMoveScores(new ConstantFlipScores(20)));
    }

    private static double[] Score(IEvaluationExecutor<BoolVector> evaluator, Neighbors<BoolVector> neighbors)
    {
        return evaluator.TryScore(neighbors, 4.0, Random).ShouldNotBeNull().Select(static score => score[0]).ToArray();
    }

    private static IRandomNumberGenerator Random => RandomNumberGenerator.Create(42);

    private static IEvaluationExecutor<BoolVector> Resolve<TEvaluator>(TEvaluator evaluator)
        where TEvaluator : IOperator<Evaluation, BoolVector>
    {
        return ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(evaluator);
    }

    // Offers a move that has scores, but does not pass the question on.
    private sealed class NeighborsWithoutScores() : Neighbors<BoolVector>(MoveScoringEvaluatorTests.Current)
    {
        public override int Count => 1;
        public override BoolVector Build(int index) => GetMove(index).Apply(Current);
        public override IMove<BoolVector> GetMove(int index) => new ShiftMove(1);
        public override Neighbors<BoolVector> Select(IReadOnlyList<int> indices)
        {
            return indices.Count == 0 ? Neighbors.FromBuilt(Current, []) : this;
        }
    }

    // Rotates the bits, which the problem has no scores for.
    private readonly record struct ShiftMove(int Offset) : IMove<BoolVector>
    {
        public BoolVector Apply(BoolVector candidate)
        {
            var offset = Offset;
            return new BoolVector(Enumerable.Range(0, candidate.Count).Select(index => candidate[(index + offset) % candidate.Count]));
        }
    }

    private sealed record ShiftScores : IScoresMoves<BoolVector, ShiftMove>
    {
        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<ShiftMove> moves)
        {
            return [.. moves.Select(move => (ObjectiveVector)WeightProblem.Weigh(move.Apply(current)))];
        }
    }

    private readonly record struct ReversalMove : IMove<BoolVector>
    {
        public BoolVector Apply(BoolVector candidate) => new(candidate.Reverse());
    }

    private sealed record ReversalScores : IScoresMoves<BoolVector, ReversalMove>
    {
        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<ReversalMove> moves)
        {
            return [.. moves.Select(move => (ObjectiveVector)WeightProblem.Weigh(move.Apply(current)))];
        }
    }

    private sealed record ConstantFlipScores(double Score) : IScoresMoves<BoolVector, BitFlipMove>
    {
        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<BitFlipMove> moves)
        {
            return [.. moves.Select(_ => (ObjectiveVector)Score)];
        }
    }

    private sealed record ShiftAndFlipScores : IScoresMoves<BoolVector, ShiftMove>, IScoresMoves<BoolVector, BitFlipMove>
    {
        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<ShiftMove> moves)
        {
            return [.. moves.Select(static _ => (ObjectiveVector)0.0)];
        }

        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<BitFlipMove> moves)
        {
            return [.. moves.Select(static _ => (ObjectiveVector)0.0)];
        }
    }

    private sealed class WeightProblem()
        : SingleSolutionProblem<WeightProblem, BoolVector, BoolVectorSearchSpace>(SingleObjective.Minimize, new BoolVectorSearchSpace(4)),
          IScoresMoves<BoolVector, BitFlipMove>
    {
        public static double Weigh(BoolVector candidate) => candidate.Index().Sum(static bit => bit.Item ? bit.Index + 1 : 0);

        public override ObjectiveVector Evaluate(
            BoolVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return Weigh(candidate);
        }

        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<BitFlipMove> moves)
        {
            return [.. moves.Select(move => (ObjectiveVector)Weigh(move.Apply(current)))];
        }
    }
}
