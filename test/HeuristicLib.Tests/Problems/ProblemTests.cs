using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Problems;

public class FuncProblemTests
{
    private static readonly ObjectiveDirections TwoObjectives =
        MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize);

    [Fact]
    public void Create_UsesTheGivenObjectiveAndSearchSpace()
    {
        var searchSpace = DummySearchSpace<int>.Instance;

        var problem = FuncProblem.Create((int x) => x, searchSpace, SingleObjective.Maximize);

        problem.Objective.ShouldBe(SingleObjective.Maximize);
        problem.SearchSpace.ShouldBeSameAs(searchSpace);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AnInvalidMaxDegreeOfParallelism_IsRejectedWhenTheProblemIsCreated(int maxDegreeOfParallelism)
    {
        foreach (var create in FunctionsOfOneCandidate((_, _, _) => 0.0))
            Should.Throw<ArgumentOutOfRangeException>(() => create(maxDegreeOfParallelism)).ActualValue.ShouldBe(maxDegreeOfParallelism);
    }

    [Fact]
    public void Evaluate_CallsTheFunctionForEveryRequestIncludingRepeatedSolutions()
    {
        var calls = new List<int>();
        var problem = FuncProblem.Create((int x) =>
        {
            calls.Add(x);
            return x * 2.5;
        }, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

        var random = RandomNumberGenerator.NoRandom;
        problem.Evaluate(4, random, TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)10.0);
        problem.Evaluate(4, random, TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)10.0);
        problem.Evaluate(-2, random, TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)(-5.0));
        calls.ShouldBe([4, 4, -2]);
    }

    [Fact]
    public void ABatchFunction_ReceivesTheBatchTheGeneratorAndTheTokenInOneCall()
    {
        IReadOnlyList<int> candidates = [4, 4, -2];
        var random = DummyRandomNumberGenerator.Instance;
        var calls = new List<(IReadOnlyList<int> Candidates, IRandomNumberGenerator Random, CancellationToken Token)>();
        var searchSpace = DummySearchSpace<int>.Instance;
        var problem = FuncProblem.Create((IReadOnlyList<int> batch, IRandomNumberGenerator own, CancellationToken token) =>
        {
            calls.Add((batch, own, token));
            return batch.Select(x => new ObjectiveVector(x * 2.5)).ToArray();
        }, searchSpace, SingleObjective.Maximize);

        problem.Evaluate(candidates, random, TestContext.Current.CancellationToken).ShouldBe([10.0, 10.0, -5.0]);

        problem.Objective.ShouldBe(SingleObjective.Maximize);
        problem.SearchSpace.ShouldBeSameAs(searchSpace);
        var call = calls.ShouldHaveSingleItem();
        call.Candidates.ShouldBeSameAs(candidates);
        call.Random.ShouldBeSameAs(random);
        call.Token.ShouldBe(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void ABatchFunction_IsNotCalledForAnEmptyBatchOrACanceledToken()
    {
        var token = new CancellationToken(canceled: true);
        var problem = Problem(SingleObjective.Minimize, _ => throw new InvalidOperationException("The function was called."));

        problem.Evaluate([], RandomNumberGenerator.NoRandom, token).ShouldBeEmpty();
        Should.Throw<OperationCanceledException>(() => problem.Evaluate([1], RandomNumberGenerator.NoRandom, token))
            .CancellationToken.ShouldBe(token);
    }

    // The expected number of vectors for two candidates is two, and each holds one value for each of the two objectives.
    [Theory]
    [InlineData(1, 2, "returned 1 objective vectors for 2 candidates")]
    [InlineData(2, 2, null)]
    [InlineData(3, 2, "returned 3 objective vectors for 2 candidates")]
    [InlineData(2, 1, "an objective vector with 1 values, but the problem has 2 objectives")]
    [InlineData(2, 3, "an objective vector with 3 values, but the problem has 2 objectives")]
    public void ABatchFunctionWithAResultOfAnotherShape_IsRejected(int vectorCount, int lastLength, string? message)
    {
        var last = new ObjectiveVector(new double[lastLength]);
        ObjectiveVector[] vectors = [.. Enumerable.Repeat(new ObjectiveVector(1.0, 2.0), vectorCount - 1), last];
        var problem = Problem(TwoObjectives, _ => vectors);

        var thrown = Record.Exception(() => problem
            .Evaluate([1, 2], RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken)
            .ShouldBe(vectors));

        if (message is null)
            thrown.ShouldBeNull();
        else
            thrown.ShouldBeOfType<InvalidOperationException>().Message.ShouldContain(message);
    }

    [Fact]
    public void AFunctionOfOneCandidateWithAnotherNumberOfValues_IsRejected()
    {
        var problem = FuncProblem.Create((int x) => (double)x, DummySearchSpace<int>.Instance, TwoObjectives);

        Should.Throw<InvalidOperationException>(() =>
                problem.Evaluate([1], RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken))
            .Message.ShouldContain("an objective vector with 1 values, but the problem has 2 objectives");
    }

    // Each call waits until all four have started, so it needs four threads.
    [Fact]
    public void AFunctionOfOneCandidate_RunsForSeveralCandidatesAtOnce()
    {
        using var barrier = new Barrier(4);
        foreach (var create in FunctionsOfOneCandidate(WaitForTheOthers))
        {
            create(4).Evaluate([4, 3, 2, 1], RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken)
                .ShouldBe([4.0, 3.0, 2.0, 1.0]);
        }

        double WaitForTheOthers(int x, IRandomNumberGenerator? random, CancellationToken? token)
        {
            barrier.SignalAndWait(TimeSpan.FromSeconds(30)).ShouldBeTrue();
            return x;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AFunctionOfOneCandidate_ReceivesARandomSourceOfItsOwnAndTheToken(int maxDegreeOfParallelism)
    {
        var token = TestContext.Current.CancellationToken;
        var source = RandomNumberGenerator.Create(1);
        var expected = Enumerable.Range(0, 20).Select(index => (ObjectiveVector)source.Fork(index).NextDouble()).ToArray();
        // The functions that take no random source come last.
        var problems = FunctionsOfOneCandidate((_, random, received) =>
        {
            (received ?? token).ShouldBe(token);
            return random!.NextDouble();
        }).Take(4);

        foreach (var create in problems)
            create(maxDegreeOfParallelism).Evaluate(new int[20], RandomNumberGenerator.Create(1), token).ShouldBe(expected);
    }

    [Fact]
    public void ABatchFunctionWithoutAToken_ReceivesTheBatchAndTheGenerator()
    {
        IReadOnlyList<int> candidates = [1, 2];
        var random = DummyRandomNumberGenerator.Instance;
        var problem = FuncProblem.Create((IReadOnlyList<int> batch, IRandomNumberGenerator own) =>
        {
            batch.ShouldBeSameAs(candidates);
            own.ShouldBeSameAs(random);
            return new ObjectiveVector[] { 3.0, 4.0 };
        }, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

        problem.Evaluate(candidates, random, TestContext.Current.CancellationToken).ShouldBe([3.0, 4.0]);
    }

    // Every way to create a problem from a function of one candidate, given the degree of parallelism.
    private static Func<int, FuncProblem<int, DummySearchSpace<int>>>[] FunctionsOfOneCandidate(
        Func<int, IRandomNumberGenerator?, CancellationToken?, double> f)
    {
        var space = DummySearchSpace<int>.Instance;
        var minimize = SingleObjective.Minimize;
        return
        [
            degree => FuncProblem.Create((int x, IRandomNumberGenerator random) => f(x, random, null), space, minimize, degree),
            degree => FuncProblem.Create(
                (int x, IRandomNumberGenerator random, CancellationToken token) => f(x, random, token), space, minimize, degree),
            degree => FuncProblem.Create(
                (int x, IRandomNumberGenerator random) => new ObjectiveVector(f(x, random, null)), space, minimize, degree),
            degree => FuncProblem.Create(
                (int x, IRandomNumberGenerator random, CancellationToken token) => new ObjectiveVector(f(x, random, token)),
                space, minimize, degree),
            degree => FuncProblem.Create((int x) => f(x, null, null), space, minimize, degree),
            degree => FuncProblem.Create((int x) => new ObjectiveVector(f(x, null, null)), space, minimize, degree),
            degree => new FuncProblem<int, DummySearchSpace<int>>((int x) => new[] { f(x, null, null) }, space, minimize, degree)
        ];
    }

    private static FuncProblem<int, DummySearchSpace<int>> Problem(
        ObjectiveDirections objective, Func<IReadOnlyList<int>, IReadOnlyList<ObjectiveVector>> evaluate)
    {
        return FuncProblem.Create(evaluate, DummySearchSpace<int>.Instance, objective);
    }
}
