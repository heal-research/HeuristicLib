using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.Composition;

/// <summary>How evaluators score neighbors that are not built yet.</summary>
public sealed class NeighborScoringTests
{
    private static readonly BoolVector Current = new(true, false, true, false);

    // The weights 1, 2, 3 and 4, so flips give 3, 6, 1 and 8 from 4.
    private static readonly WeightProblem Problem = new();

    private static readonly double[] FlipScores = [3, 6, 1, 8];

    [Fact]
    public void ProblemEvaluator_ScoresTheMovesTheProblemKnows()
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>());

        evaluator.TryScore(Flips(), 4.0, Random).ShouldNotBeNull().Select(static score => score[0]).ShouldBe(FlipScores);
        evaluator.TryScore(Neighbors.FromBuilt(Current, [Current]), 4.0, Random).ShouldBeNull();
    }

    [Fact]
    public void Counted_CountsScoredNeighborsAsCandidatesAndSeparately()
    {
        var (candidates, scored) = (new Counter(), new Counter());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var evaluator = scope.For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(new ProblemEvaluator<BoolVector>()
                .Counted(candidates, OperatorCountMetric.Candidates)
                .Counted(scored, OperatorCountMetric.ScoredNeighbors));

        evaluator.TryScore(Flips(), 4.0, Random).ShouldNotBeNull();
        evaluator.TryScore(Neighbors.FromBuilt(Current, [Current]), 4.0, Random).ShouldBeNull();
        evaluator.Evaluate([Current], Random);

        scope.Resolve(candidates).CurrentCount.ShouldBe(5);
        scope.Resolve(scored).CurrentCount.ShouldBe(4);
    }

    [Fact]
    public void ScaledToBestKnown_ScalesTheScores()
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>().ScaledToBestKnown(2.0));
        var quality = evaluator.Evaluate([Current], Random)[0];

        var scores = evaluator.TryScore(Flips(), quality, Random).ShouldNotBeNull();

        scores.Zip(evaluator.Evaluate(Flips().BuildAll(), Random))
            .ShouldAllBe(static pair => Math.Abs(pair.First[0] - pair.Second[0]) < 1e-12);
    }

    [Fact]
    public void AnEvaluatorThatKnowsNoNeighbors_ScoresNothing()
    {
        Resolve(RepeatingEvaluator.Create(new ProblemEvaluator<BoolVector>(), repetitions: 1))
            .TryScore(Flips(), 4.0, Random)
            .ShouldBeNull();
    }

    [Fact]
    public void VerifyingScores_RejectsAWrongScoreOfAnyNeighbor()
    {
        Resolve(new ProblemEvaluator<BoolVector>().VerifyingScores()).TryScore(Flips(), 4.0, Random).ShouldNotBeNull().Count.ShouldBe(4);

        // A wrong quality of the current solution makes every score wrong.
        Should.Throw<InvalidOperationException>(() => Resolve(new ProblemEvaluator<BoolVector>().VerifyingScores())
            .TryScore(Flips(), 5.0, Random))
            .Message.ShouldContain(nameof(WeightProblem));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Examine_GivesTheSameQualitiesWithAndWithoutScores(bool withScores)
    {
        IOperator<Evaluation, BoolVector> evaluator = new ProblemEvaluator<BoolVector>();
        var examined = Resolve(withScores ? evaluator : RepeatingEvaluator.Create(evaluator, repetitions: 1))
            .Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem);

        examined.Qualities.Select(static quality => quality[0]).ShouldBe(FlipScores);
        examined.Confirm(2).ShouldBe(new BoolVector(true, false, false, false).ToEvaluated(1.0));
    }

    [Fact]
    public void Confirm_RejectsAScoreThatTheFullEvaluationContradicts()
    {
        var examined = Resolve(new ProblemEvaluator<BoolVector>()).Examine(Flips(), Current.ToEvaluated(5.0), Random, Problem);

        Should.Throw<InvalidOperationException>(() => examined.Confirm(0)).Message.ShouldContain(nameof(BitFlipMove));
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void ThrowIfContradicted_RejectsAFiniteScoreForAValueThatIsNot(double evaluated)
    {
        Should.Throw<InvalidOperationException>(() => MoveScores.ThrowIfContradicted(Problem, new BitFlipMove(0), 4.0, 1.0, evaluated));
        Should.Throw<InvalidOperationException>(() => MoveScores.ThrowIfContradicted(Problem, new BitFlipMove(0), 4.0, evaluated, 1.0));
        MoveScores.ThrowIfContradicted(Problem, new BitFlipMove(0), 4.0, evaluated, evaluated);
    }

    [Fact]
    public void Accept_TakesTheScoreAndEvaluatesNothing()
    {
        var candidates = new Counter();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var evaluator = scope.For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(new ProblemEvaluator<BoolVector>().Counted(candidates, OperatorCountMetric.Candidates));

        // The current quality is a little off, as it is when it is a score itself.
        var examined = evaluator.Examine(Flips(), Current.ToEvaluated(4.5), Random, Problem);

        examined.Accept(0).ShouldBe(examined.Neighbors.Build(0).ToEvaluated(examined.Qualities[0]));
        scope.Resolve(candidates).CurrentCount.ShouldBe(4);
    }

    // What rounding leaves of a large quality would look like a wrong score later.
    [Fact]
    public void Accept_EvaluatesANeighborInFullWhenALargeQualityGoesAway()
    {
        var problem = new RoundingProblem();
        var evaluator = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, RoundingProblem>(problem)
            .Resolve(new ProblemEvaluator<BoolVector>());
        var current = new BoolVector(true, false);
        var examined = evaluator.Examine(
            Neighbors.FromMoves(current, (BitFlipMove[])[new(0), new(1)]), current.ToEvaluated(RoundingProblem.Penalty + 0.1), Random,
            problem);

        examined.Qualities[0][0].ShouldNotBe(0.1);
        examined.Accept(0).ObjectiveVector[0].ShouldBe(0.1);
        examined.Accept(1).ObjectiveVector.ShouldBe(examined.Qualities[1]);
    }

    // Four neighbors would use up the limit. One evaluation stays for the neighbor that is confirmed first. The next one has
    // none, and neither the fallback nor its score is the quality of a confirmed neighbor.
    [Theory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData(1000.0, false)]
    public void ALimit_KeepsOneEvaluationForTheConfirmation(double? fallback, bool enforceLimitWithinBatch)
    {
        ObjectiveVector? fallbackVector = fallback is double value ? new ObjectiveVector(value) : null;
        var (candidates, scored) = (new Counter(), new Counter());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var evaluator = scope.For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(new ProblemEvaluator<BoolVector>()
                .Counted(candidates, OperatorCountMetric.Candidates)
                .Counted(scored, OperatorCountMetric.ScoredNeighbors)
                .LimitEvaluations(4, fallbackVector, enforceLimitWithinBatch));

        var examined = evaluator.Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem);
        examined.Qualities.Select(static quality => quality[0]).ShouldBe(FlipScores.Take(3));

        examined.Confirm(0).ShouldBe(examined.Accept(0));
        (scope.Resolve(candidates).CurrentCount, scope.Resolve(scored).CurrentCount).ShouldBe((4, 3));
        examined.Confirm(1).ShouldBeNull();
        examined.Accept(1).ObjectiveVector.ShouldBeSameAs(examined.Qualities[1]);
        scope.Resolve(candidates).CurrentCount.ShouldBe(4);
    }

    // Two scores and two full evaluations of their neighbors use up a limit of 4. A third score could not be compared.
    [Fact]
    public void VerifyingScores_ReturnsOnlyTheScoresALimitLetsItCompare()
    {
        Resolve(new ProblemEvaluator<BoolVector>().LimitEvaluations(4, enforceLimitWithinBatch: true).VerifyingScores())
            .TryScore(Flips(), 4.0, Random)
            .ShouldNotBeNull().Count
            .ShouldBe(1);
    }

    // A limit with one evaluation left asks so to learn whether the neighbors have scores.
    [Fact]
    public void AnEmptyBatch_TellsWhetherItsNeighborsWouldHaveScores()
    {
        var unscored = Neighbors.FromMoves(Current, (BitSwapMove[])[new(0, 1)]);
        var built = Neighbors.FromBuilt(Current, Flips().BuildAll());

        Flips().Take(0).ScoreWith(Problem, 4.0).ShouldNotBeNull().ShouldBeEmpty();
        Neighbors.Mix(Current, [(Flips(), 1), (Neighbors.Unchanged(Current, 1), 0)])
            .Take(0)
            .ScoreWith(Problem, 4.0)
            .ShouldNotBeNull()
            .ShouldBeEmpty();
        Flips().Take(0).ScoreWith(Problem, double.PositiveInfinity).ShouldBeNull();
        unscored.Take(0).ScoreWith(Problem, 4.0).ShouldBeNull();
        built.Take(0).ScoreWith(Problem, 4.0).ShouldBeNull();
        // Neighbors of several kinds have scores only when the problem scores each kind.
        Neighbors.Mix(Current, [(Flips(), 1), (unscored, 0)]).Take(0).Take(0).ScoreWith(Problem, 4.0).ShouldBeNull();
        Neighbors.Mix(Current, [(built, 1), (unscored, 0)]).Take(0).ScoreWith(Problem, 4.0).ShouldBeNull();
    }

    // A counter or a cache around the limit would otherwise see a candidate that nothing evaluates.
    [Fact]
    public void Confirm_AsksNothingOfAUsedUpLimit()
    {
        var requests = new Counter();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var evaluator = scope.For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(new ProblemEvaluator<BoolVector>().LimitEvaluations(4).Counted(requests, OperatorCountMetric.Candidates));

        var examined = evaluator.Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem);
        examined.Confirm(0);
        examined.Confirm(1);

        scope.Resolve(requests).CurrentCount.ShouldBe(4);
    }

    // The scores leave one evaluation, so the full evaluation is a real one although nothing is left after it.
    [Fact]
    public void AWrongScore_IsRejectedByTheLastEvaluationOfALimit()
    {
        var examined = Resolve(new ProblemEvaluator<BoolVector>().LimitEvaluations(5))
            .Examine(Flips(), Current.ToEvaluated(5.0), Random, Problem);

        Should.Throw<InvalidOperationException>(() => examined.Confirm(0));
    }

    // Another thread can use up the limit between the scores and the confirmation, which then has to return null. No fallback
    // may pass for a quality, and no fallback may look like a wrong score.
    [Fact]
    public void SeveralThreadsOnOneLimit_GetNoFallbackAsAQuality()
    {
        for (var round = 0; round < 50; round++)
        {
            var evaluator = Resolve(new ProblemEvaluator<BoolVector>().LimitEvaluations(500, enforceLimitWithinBatch: true));
            Parallel.For(0, 8, new ParallelOptions { CancellationToken = TestContext.Current.CancellationToken }, _ =>
            {
                while (evaluator.Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem) is { Qualities.Count: > 0 } examined)
                {
                    examined.Qualities.Select(static quality => quality[0]).ShouldBe(FlipScores[..examined.Qualities.Count]);
                    if (examined.Confirm(0) is EvaluatedCandidate<BoolVector> confirmed)
                        confirmed.ObjectiveVector[0].ShouldBe(FlipScores[0]);
                }
            });
        }
    }

    // The evaluation of a forbidden neighbor equals the fallback of the limit, and it is still a real one.
    [Fact]
    public void AnInfiniteQuality_IsNotTakenForTheFallbackOfALimit()
    {
        var problem = FuncProblem.Create(
            static (BoolVector _) => double.PositiveInfinity, new BoolVectorSearchSpace(4), SingleObjective.Minimize);
        var evaluator = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, IProblem<BoolVector, BoolVectorSearchSpace>>(problem)
            .Resolve(new ProblemEvaluator<BoolVector>().LimitEvaluations(3, enforceLimitWithinBatch: true));

        evaluator.EvaluateWithinLimit(Flips().BuildAll(), Random)
            .ShouldBe([double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity]);
    }

    // Accepting builds the neighbor, and confirming it evaluates it once, however often either is asked for.
    [Fact]
    public void Confirm_EvaluatesANeighborOnce()
    {
        var candidates = new Counter();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var evaluator = scope.For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(new ProblemEvaluator<BoolVector>().Counted(candidates, OperatorCountMetric.Candidates));
        var examined = evaluator.Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem);

        var accepted = examined.Accept(1);
        examined.Confirm(1).ShouldNotBeNull().Candidate.ShouldBeSameAs(accepted.Candidate);
        examined.Confirm(1).ShouldBe(examined.Neighbors.Build(1).ToEvaluated(6.0));

        scope.Resolve(candidates).CurrentCount.ShouldBe(4 + 1);
        examined.Confirm(2).ShouldNotBeNull().ObjectiveVector[0].ShouldBe(1);
    }

    [Fact]
    public void Examine_RejectsNeighborsOfAnotherSolution()
    {
        var other = new BoolVector(true, true, true, true).ToEvaluated(10.0);

        Should.Throw<ArgumentException>(() => Resolve(new ProblemEvaluator<BoolVector>()).Examine(Flips(), other, Random, Problem));
        Resolve(new ProblemEvaluator<BoolVector>())
            .Examine(Flips(), new BoolVector(true, false, true, false).ToEvaluated(4.0), Random, Problem).Qualities.Count
            .ShouldBe(4);
    }

    // Two flips are known, and the limit has one evaluation left. The third flip takes it, and the fourth one is left out.
    // A score needs an evaluation of its own, so a cache only helps neighbors without scores.
    [Fact]
    public void ACacheAroundALimit_AnswersKnownNeighborsWithoutAnEvaluation()
    {
        var evaluator = Resolve(new BuiltNeighborsEvaluator(new ProblemEvaluator<BoolVector>()
            .LimitEvaluations(4, enforceLimitWithinBatch: true)
            .Cached()));
        evaluator.Evaluate([Current, .. Flips().BuildAll().Take(2)], Random);

        evaluator.Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem).Qualities
            .Select(static quality => quality[0])
            .ShouldBe([3, 6, 1]);
        evaluator.Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem).Qualities
            .Select(static quality => quality[0])
            .ShouldBe([3, 6, 1]);
    }

    // Without scores, the limit leaves the answer to the cache even when it has no evaluation left.
    [Fact]
    public void ACacheAroundAUsedUpLimit_KnowsFinishedNeighbors()
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>().LimitEvaluations(3, enforceLimitWithinBatch: true).Cached());
        var mutants = Neighbors.FromBuilt(Current, Flips().BuildAll());

        evaluator.Examine(mutants, Current.ToEvaluated(4.0), Random, Problem).Qualities
            .Select(static quality => quality[0])
            .ShouldBe([3, 6, 1]);
        evaluator.Examine(mutants, Current.ToEvaluated(4.0), Random, Problem).Qualities
            .Select(static quality => quality[0])
            .ShouldBe([3, 6, 1]);
    }

    // For a best-known value of zero, the scaling keeps a value or makes it infinite.
    [Theory]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference, 4.0, true)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference, 0.0, true)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, 0.0, true)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity, double.PositiveInfinity, false)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.NaN, double.NaN, false)]
    public void ScaledToABestKnownOfZero_FiniteQualitiesHaveScores(
        RelativeQualityZeroBestKnownPolicy policy, double quality, bool hasScores)
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>().ScaledToBestKnown(0.0, policy));

        (evaluator.TryScore(Flips(), quality, Random) is not null).ShouldBe(hasScores);
    }

    // An observer around unchanged neighbors does not take the scores from the neighbors next to them.
    [Fact]
    public void ObservedUnchangedNeighbors_KeepTheScoresOfAMixedBatch()
    {
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem);
        var unchanged = scope.Resolve(new NoChangeMutator<BoolVector>().Observed(new IgnoringReceiver())).DrawNeighbors(Current, 2, Random);
        var evaluator = scope.Resolve(new ProblemEvaluator<BoolVector>());
        var mixed = Neighbors.Mix(Current, [(unchanged, 0), (Flips(), 2), (unchanged, 1)]);

        evaluator.TryScore(mixed, 4.0, Random).ShouldBe([4.0, 1.0, 4.0]);
        evaluator.TryScore(mixed.Take(0), 4.0, Random).ShouldNotBeNull().ShouldBeEmpty();
        evaluator.TryScore(mixed.Select([0, 2]), 4.0, Random).ShouldBeNull("Unchanged neighbors on their own are evaluated.");
        evaluator.TryScore(Neighbors.Mix(Current, [(unchanged, 0), (Neighbors.Unchanged(Current, 1), 0)]), 4.0, Random).ShouldBeNull();
    }

    // The observer wraps a batch of flips, unchanged neighbors and finished mutants. Only those that are picked have a say.
    [Fact]
    public void NeighborsThatNobodyPicked_DecideNothingAboutTheScores()
    {
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem);
        var evaluator = scope.Resolve(new ProblemEvaluator<BoolVector>());
        var observed = scope.Resolve(new ThreeKindsMutator().Observed(new IgnoringReceiver())).DrawNeighbors(Current, 3, Random);

        evaluator.TryScore(Neighbors.Mix(Current, [(observed, 0), (Flips(), 2)]), 4.0, Random).ShouldBe([3.0, 1.0]);
        evaluator.TryScore(Neighbors.Mix(Current, [(observed, 0), (Flips(), 2), (observed, 1)]), 4.0, Random).ShouldBe([3.0, 1.0, 4.0]);
        evaluator.TryScore(Neighbors.Mix(Current, [(observed, 1), (Neighbors.Unchanged(Current, 1), 0)]), 4.0, Random).ShouldBeNull();
        evaluator.TryScore(Neighbors.Mix(Current, [(observed, 2), (Flips(), 2)]), 4.0, Random).ShouldBeNull();
    }

    private sealed record ThreeKindsMutator : Operator<Mutation, BoolVector>
    {
        protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
            ResolutionScope<BoolVector, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
        {
            return new Executor();
        }

        private sealed class Executor : MutationExecutor<BoolVector>
        {
            public override IReadOnlyList<BoolVector> Mutate(IReadOnlyList<BoolVector> parents, IRandomNumberGenerator random) => parents;

            public override Neighbors<BoolVector> DrawNeighbors(BoolVector current, int count, IRandomNumberGenerator random)
            {
                var mutants = Neighbors.FromBuilt(current, [new BoolVector(true, true, true, true)]);
                return Neighbors.Mix(current, [(Flips(), 0), (Neighbors.Unchanged(current, 1), 0), (mutants, 0)]);
            }
        }
    }

    private sealed class IgnoringReceiver : IObservationReceiver<MutationObservation<BoolVector>>
    {
        public Action<MutationObservation<BoolVector>> CreateRecorder(RunResults results) => static _ => { };
    }

    private sealed record BuiltNeighborsEvaluator(IOperator<Evaluation, BoolVector> Child) : WrappingOperator<Evaluation, BoolVector>(Child)
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<BoolVector, TSearchSpace, TProblem, TSearchState> scope)
        {
            return new Executor(scope.Resolve(ChildOperator));
        }

        private sealed class Executor(IEvaluationExecutor<BoolVector> child) : EvaluationExecutor<BoolVector>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<BoolVector> candidates, IRandomNumberGenerator random)
            {
                return child.Evaluate(candidates, random);
            }

            public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
                IReadOnlyList<BoolVector> candidates, IRandomNumberGenerator random)
            {
                return child.EvaluateWithinLimit(candidates, random);
            }

            public override IReadOnlyList<ObjectiveVector>? TryScore(
                Neighbors<BoolVector> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
            {
                return null;
            }
        }
    }

    // The inner evaluator leaves out all candidates but the first one of each call, as a limit in it would.
    [Fact]
    public void ALimit_CountsOnlyWhatTheEvaluatorInsideItEvaluated()
    {
        var evaluator = Resolve(new OneAtATimeEvaluator(new ProblemEvaluator<BoolVector>())
            .LimitEvaluations(3, enforceLimitWithinBatch: true));
        var candidates = Flips().BuildAll();

        Enumerable.Range(0, 4).Select(_ => evaluator.EvaluateWithinLimit(candidates, Random).Count).ShouldBe([1, 1, 1, 0]);
    }

    private sealed record OneAtATimeEvaluator(IOperator<Evaluation, BoolVector> Child) : WrappingOperator<Evaluation, BoolVector>(Child)
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<BoolVector, TSearchSpace, TProblem, TSearchState> scope)
        {
            return new Executor(scope.Resolve(ChildOperator));
        }

        private sealed class Executor(IEvaluationExecutor<BoolVector> child) : EvaluationExecutor<BoolVector>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<BoolVector> candidates, IRandomNumberGenerator random)
            {
                return child.Evaluate(candidates, random);
            }

            public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
                IReadOnlyList<BoolVector> candidates, IRandomNumberGenerator random)
            {
                return child.EvaluateWithinLimit([candidates[0]], random);
            }

            public override IReadOnlyList<ObjectiveVector>? TryScore(
                Neighbors<BoolVector> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
            {
                return null;
            }
        }
    }

    // One evaluation is the initial one and one is kept back. The rest is for scores, which never cross the limit.
    [Theory]
    [InlineData(1, false, new double[0])]
    [InlineData(1, true, new double[0])]
    [InlineData(2, false, new double[0])]
    [InlineData(4, true, new double[] { 3, 6 })]
    [InlineData(4, false, new double[] { 3, 6 })]
    [InlineData(6, true, new double[] { 3, 6, 1, 8 })]
    public void NeighborsBeyondALimit_AreLeftOut(int limit, bool enforceLimitWithinBatch, double[] expected)
    {
        var (candidates, scored) = (new Counter(), new Counter());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var evaluator = scope.For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(new ProblemEvaluator<BoolVector>()
                .Counted(candidates, OperatorCountMetric.Candidates)
                .LimitEvaluations(limit, enforceLimitWithinBatch: enforceLimitWithinBatch)
                .Counted(scored, OperatorCountMetric.ScoredNeighbors));
        evaluator.Evaluate([Current], Random);

        var examined = evaluator.Examine(Flips(), Current.ToEvaluated(4.0), Random, Problem);

        examined.Qualities.Select(static quality => quality[0]).ShouldBe(expected);
        examined.Neighbors.Count.ShouldBe(expected.Length);
        scope.Resolve(candidates).CurrentCount.ShouldBe(1 + expected.Length);
        scope.Resolve(scored).CurrentCount.ShouldBe(expected.Length);
    }

    // Each evaluator stands around a limit of 3 evaluations, or around none. Repetitions evaluate all candidates once before
    // they evaluate any of them again, so the limit covers none of them completely.
    [Fact]
    public void EvaluateWithinLimit_IsPassedOnByEveryEvaluatorAroundALimit()
    {
        IOperator<Evaluation, BoolVector> free = new ProblemEvaluator<BoolVector>();
        (Func<IOperator<Evaluation, BoolVector>, IOperator<Evaluation, BoolVector>> Around, int Expected)[] cases =
        [
            (static evaluator => evaluator, 3),
            (static evaluator => evaluator.Cached(), 3),
            (static evaluator => evaluator.Counted(new Counter(), OperatorCountMetric.Candidates), 3),
            (static evaluator => evaluator.Observed(Analyzer.BestSoFar<BoolVector>()), 3),
            (static evaluator => evaluator.WithMoveScores<BoolVector, BitFlipMove>(Problem), 3),
            (static evaluator => evaluator.VerifyingScores(), 3),
            (static evaluator => evaluator.ScaledToBestKnown(2.0), 3),
            (static evaluator => RepeatingEvaluator.Create(evaluator, repetitions: 1), 3),
            (static evaluator => RepeatingEvaluator.Create(evaluator, repetitions: 2), 0),
            (static evaluator => evaluator.LimitEvaluations(2, enforceLimitWithinBatch: true), 2),
            (static evaluator => evaluator.LimitEvaluations(100, enforceLimitWithinBatch: true), 3),
            (evaluator => ChoosePerInvocationOperator.Create([evaluator, free], [1.0, 0.0]), 3),
            (evaluator => ChoosePerInvocationOperator.Create([free, evaluator], [1.0, 0.0]), 4),
            (evaluator => ChoosePerItemOperator.Create([evaluator, free], [1.0, 0.0]), 3)
        ];

        foreach (var (around, expected) in cases)
        {
            var candidates = Flips().BuildAll();
            var evaluator = Resolve(around(new ProblemEvaluator<BoolVector>().LimitEvaluations(3, enforceLimitWithinBatch: true)));
            evaluator.EvaluateWithinLimit(candidates, Random).ShouldBe(Resolve(around(free)).Evaluate(candidates, Random).Take(expected));
            Resolve(around(free)).EvaluateWithinLimit(candidates.Take(2).ToArray(), Random).Count.ShouldBe(2);
        }
    }

    // An observer sees the candidates with a quality of their own, and no empty batch.
    [Fact]
    public void AnObserverAroundALimit_SeesOnlyWhatWasEvaluated()
    {
        var best = Analyzer.BestSoFar<BoolVector>();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var evaluator = scope.For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(new ProblemEvaluator<BoolVector>().LimitEvaluations(3, enforceLimitWithinBatch: true)
            .Counted(best.Evaluations, OperatorCountMetric.Candidates).Observed(best));

        evaluator.EvaluateWithinLimit(Flips().BuildAll(), Random);
        evaluator.EvaluateWithinLimit(Flips().BuildAll(), Random).ShouldBeEmpty();

        scope.Results.Result(best).ToArray()[^1].Evaluations.ShouldBe(3);
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.NaN)]
    public void ACurrentSolutionWithoutAFiniteQuality_HasNoScoredNeighbors(double quality)
    {
        var evaluator = Resolve(new ProblemEvaluator<BoolVector>());

        evaluator.TryScore(Flips(), quality, Random).ShouldBeNull();
        evaluator.Examine(Flips(), Current.ToEvaluated(quality), Random, Problem).Qualities
            .Select(static score => score[0])
            .ShouldBe(FlipScores);
    }

    // The scores start from the quality, so its rounding is in them. A small quality leaves no room for that, and neither does
    // a large quality that hardly changes.
    [Theory]
    [InlineData(1e20, 0.0, 3.0, false)]
    [InlineData(1e3, 0.0, 3.0, true)]
    [InlineData(1e7, 1e7 - 0.5, 1e7 + 0.5, true)]
    [InlineData(1e-8, 0.9e-8, 1.1e-8, true)]
    [InlineData(0.3, 0.1, 0.30000000000000004 - 0.2, false)]
    public void ThrowIfContradicted_TellsRoundingFromAWrongScore(double quality, double score, double evaluated, bool isWrong)
    {
        var compare = () => MoveScores.ThrowIfContradicted(Problem, new BitFlipMove(0), quality, score, evaluated);

        if (isWrong)
            Should.Throw<InvalidOperationException>(compare);
        else
            compare();
    }

    // Each evaluation of the problem returns another number, so two equal neighbors differ from each other and from the
    // candidate.
    [Fact]
    public void ABatchOfOnlyUnchangedNeighbors_IsEvaluatedHoweverItIsMixed()
    {
        var calls = 0;
        var problem = FuncProblem.Create((BoolVector _) => (double)++calls, new BoolVectorSearchSpace(4), SingleObjective.Minimize);
        var evaluator = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, IProblem<BoolVector, BoolVectorSearchSpace>>(problem)
            .Resolve(new ProblemEvaluator<BoolVector>());
        var mixed = Neighbors.Mix(Current, [(Neighbors.Unchanged(Current, 1), 0), (Neighbors.Unchanged(Current, 1), 0)]);

        evaluator.Examine(mixed, Current.ToEvaluated(0.0), Random, problem).Qualities.Select(static quality => quality[0]).ShouldBe([1, 2]);
        Neighbors.Mix(Current, [(mixed, 1), (Neighbors.Unchanged(Current, 1), 0)]).ScoreWith(Problem, 4.0).ShouldBeNull();
        Neighbors.Mix(Current, [(mixed, 1), (Flips(), 2)])
            .ScoreWith(Problem, 4.0)
            .ShouldNotBeNull()
            .Select(static score => score[0])
            .ShouldBe([4, 1]);
    }

    // Nested random choices give such batches. Only the unchanged neighbor is picked from the inner one.
    [Fact]
    public void AMixedBatchOfMixedBatches_IsScoredLikeOneBatch()
    {
        var inner = Neighbors.Mix(Current, [(Neighbors.Unchanged(Current, 1), 0), (Flips(), 2)]);

        Neighbors.Mix(Current, [(inner, 0), (Flips(), 0)])
            .ScoreWith(Problem, 4.0)
            .ShouldNotBeNull()
            .Select(static score => score[0])
            .ShouldBe([4, 3]);
    }

    [Fact]
    public void ADerivedProblem_HasNoScoresUntilItSaysSo()
    {
        MoveScores.Of<BoolVector, BitFlipMove>(new WeightProblem()).ShouldNotBeNull();
        MoveScores.Of<BoolVector, BitFlipMove>(new DerivedWeightProblem()).ShouldBeNull();
        MoveScores.Of<BoolVector, BitFlipMove>(new ScoredDerivedWeightProblem()).ShouldNotBeNull();
    }

    // The first child of the choice is an ordinary evaluator, and the other one returns another quality.
    [Fact]
    public void AChoiceOfEvaluators_ScoresNothing()
    {
        IOperator<Evaluation, BoolVector>[] children = [
            new ProblemEvaluator<BoolVector>(), new ProblemEvaluator<BoolVector>().ScaledToBestKnown(2.0)
        ];

        foreach (var evaluator in (IEvaluationExecutor<BoolVector>[])[
            Resolve(ChoosePerInvocationOperator.Create(children)), Resolve(ChoosePerItemOperator.Create(children))
        ])
            Enumerable.Range(0, 10).ShouldAllBe(seed => evaluator.TryScore(Flips(), 4.0, RandomNumberGenerator.Create(seed)) == null);
    }

    private static IRandomNumberGenerator Random => RandomNumberGenerator.Create(1);

    private static Neighbors<BoolVector> Flips()
    {
        return Neighbors.FromMoves(Current, new BitFlipNeighborhood().ListMoves(Current, Problem.SearchSpace).ToArray());
    }

    private static IEvaluationExecutor<BoolVector> Resolve(IOperator<Evaluation, BoolVector> evaluator)
    {
        return ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, WeightProblem>(Problem)
            .Resolve(evaluator);
    }

    private class DerivedWeightProblem : WeightProblem;

    private sealed class ScoredDerivedWeightProblem : DerivedWeightProblem
    {
        public override IScoresMoves<BoolVector, TMove>? FindMoveScores<TMove>() => this as IScoresMoves<BoolVector, TMove>;
    }

    private class WeightProblem()
        : SingleSolutionProblem<WeightProblem, BoolVector, BoolVectorSearchSpace>(SingleObjective.Minimize, new BoolVectorSearchSpace(4)),
          IScoresMoves<BoolVector, BitFlipMove>
    {
        public override ObjectiveVector Evaluate(
            BoolVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return candidate.Index().Sum(static bit => bit.Item ? bit.Index + 1.0 : 0);
        }

        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<BitFlipMove> moves)
        {
            moves.ShouldNotBeEmpty("A batch without moves is answered without the problem.");
            return [.. moves.Select(move => new ObjectiveVector(quality[0] + (current[move.Position] ? -1 : 1) * (move.Position + 1)))];
        }
    }

    // A set first element breaks a rule.
    private sealed class RoundingProblem()
        : SingleSolutionProblem<RoundingProblem, BoolVector, BoolVectorSearchSpace>(SingleObjective.Minimize, new BoolVectorSearchSpace(2)),
          IScoresMoves<BoolVector, BitFlipMove>
    {
        public const double Penalty = 1e12;

        public override ObjectiveVector Evaluate(
            BoolVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return 0.1 + (candidate[0] ? Penalty : 0) + (candidate[1] ? 1 : 0);
        }

        public IReadOnlyList<ObjectiveVector> ScoreMoves(BoolVector current, ObjectiveVector quality, IReadOnlyList<BitFlipMove> moves)
        {
            return [
                .. moves.Select(move => new ObjectiveVector(quality[0]
                    + (current[move.Position] ? -1 : 1) * (move.Position == 0 ? Penalty : 1)))
            ];
        }
    }
}
