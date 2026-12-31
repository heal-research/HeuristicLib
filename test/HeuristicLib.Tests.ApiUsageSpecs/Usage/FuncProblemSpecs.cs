using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Usage;

/// <summary>
/// Defining a problem from one evaluation function. The same <c>Create</c> call takes a function of one candidate, which
/// returns one objective value or several, and a function of a whole batch. Each can also take the random source and the
/// token of the run. The candidate and search space types are inferred from the arguments.
/// </summary>
public class FuncProblemSpecs
{
    private static BoundedRealVectorSearchSpace Space => new(length: 2, minimum: 0.0, maximum: 10.0);

    /// <summary>
    /// Several objective values are returned as an array, a collection expression or an objective vector.
    /// </summary>
    [Fact]
    public void AFunctionWithSeveralObjectiveValues_NeedsNoTypeArguments()
    {
        var objective = MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize);

        FuncProblem<RealVector, BoundedRealVectorSearchSpace> fromArray = FuncProblem.Create((RealVector x) => new[] { x[0], x[1] }, Space, objective);
        var fromCollection = FuncProblem.Create((RealVector x) => [x[0], x[1]], Space, objective);
        var fromVector = FuncProblem.Create((RealVector x) => new ObjectiveVector(x[0], x[1]), Space, objective);

        Evaluate(fromArray).ShouldBe([1.0, 2.0]);
        Evaluate(fromCollection).ShouldBe([1.0, 2.0]);
        Evaluate(fromVector).ShouldBe([1.0, 2.0]);
    }

    /// <summary>
    /// A number also converts to an objective vector, so both overloads accept a lambda that returns one. The overload
    /// for one value wins. A value that converts to 1 as a number and to 2 as an objective vector shows which one ran.
    /// </summary>
    [Fact]
    public void ALambdaWithOneObjectiveValue_PicksTheOverloadForOneValue()
    {
        Evaluate(FuncProblem.Create((RealVector _) => new NumberOrVector(), Space, SingleObjective.Minimize)).ShouldBe([1.0]);
        // A default literal is zero as a number and null as an objective vector.
        Evaluate(FuncProblem.Create((RealVector _) => default, Space, SingleObjective.Minimize)).ShouldBe([0.0]);
    }

    /// <summary>
    /// The usual forms of a function with one objective value compile without a cast.
    /// </summary>
    [Fact]
    public void AFunctionWithOneObjectiveValue_NeedsNoCast()
    {
        Evaluate(FuncProblem.Create((RealVector x) => x[0], Space, SingleObjective.Minimize)).ShouldBe([1.0]);
        Evaluate(FuncProblem.Create((RealVector x) => x.Count, Space, SingleObjective.Minimize)).ShouldBe([2.0]);
        Evaluate(FuncProblem.Create((RealVector x) => { return x[0] > 0 ? 3 : 0.5; }, Space, SingleObjective.Minimize)).ShouldBe([3.0]);
        Evaluate(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>(x => x[1], Space, SingleObjective.Minimize)).ShouldBe([2.0]);
        Evaluate(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>(Sum, Space, SingleObjective.Minimize)).ShouldBe([3.0]);
        Should.Throw<NotSupportedException>(() => Evaluate(FuncProblem.Create((RealVector _) => throw new NotSupportedException(), Space, SingleObjective.Minimize)));
    }

    /// <summary>
    /// A function of one candidate takes the random source and the token when it needs them, whatever it returns.
    /// </summary>
    [Fact]
    public void AFunctionOfOneCandidate_CanTakeTheRandomSourceAndTheToken()
    {
        FuncProblem<RealVector, BoundedRealVectorSearchSpace>[] problems =
        [
            FuncProblem.Create((RealVector x) => x.Sum(), Space, SingleObjective.Minimize),
            FuncProblem.Create((RealVector x, IRandomNumberGenerator _) => x.Sum(), Space, SingleObjective.Minimize),
            FuncProblem.Create(
                (RealVector x, IRandomNumberGenerator _, CancellationToken _) => x.Sum(), Space, SingleObjective.Minimize),
            FuncProblem.Create((RealVector x) => new ObjectiveVector(x.Sum()), Space, SingleObjective.Minimize),
            FuncProblem.Create((RealVector x, IRandomNumberGenerator _) => new ObjectiveVector(x.Sum()), Space, SingleObjective.Minimize),
            FuncProblem.Create(
                (RealVector x, IRandomNumberGenerator _, CancellationToken _) => new ObjectiveVector(x.Sum()),
                Space, SingleObjective.Minimize, maxDegreeOfParallelism: 4)
        ];

        foreach (var problem in problems)
            EvaluateBatch(problem).ShouldBe([3.0, 7.0]);
    }

    /// <summary>
    /// With type arguments, a lambda needs no parameter types. If it could be a function of one candidate or of a batch, it is
    /// a function of one candidate. A lambda that returns objective vectors for its candidates is one of a batch.
    /// </summary>
    [Fact]
    public void ALambdaWithoutParameterTypes_IsAFunctionOfOneCandidateWheneverItCanBe()
    {
        var two = MultiObjective.Minimize(2);

        EvaluateBatch(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>(x => [x.Count], Space, SingleObjective.Minimize))
            .ShouldBe([2.0, 2.0]);
        EvaluateBatch(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>(x => [x.Count, 1.0], Space, two))
            .ShouldBe([[2.0, 1.0], [2.0, 1.0]]);
        EvaluateBatch(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>((x, _) => [x.Count, 1.0], Space, two))
            .ShouldBe([[2.0, 1.0], [2.0, 1.0]]);
        EvaluateBatch(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>((x, _, _) => [x.Count, 1.0], Space, two))
            .ShouldBe([[2.0, 1.0], [2.0, 1.0]]);
        EvaluateBatch(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>(_ => default, Space, SingleObjective.Minimize))
            .ShouldBe([0.0, 0.0]);
        EvaluateBatch(FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>(xs => SumAll(xs), Space, SingleObjective.Minimize))
            .ShouldBe([3.0, 7.0]);
    }

    /// <summary>
    /// A function of a list of candidates evaluates the whole batch in one call and gives the same type of problem.
    /// </summary>
    [Fact]
    public void AFunctionOfABatch_TakesTheSameArguments()
    {
        FuncProblem<RealVector, BoundedRealVectorSearchSpace>[] problems =
        [
            FuncProblem.Create((IReadOnlyList<RealVector> xs) => SumAll(xs), Space, SingleObjective.Minimize),
            FuncProblem.Create((IReadOnlyList<RealVector> xs, IRandomNumberGenerator _) => SumAll(xs), Space, SingleObjective.Minimize),
            FuncProblem.Create(
                (IReadOnlyList<RealVector> xs, IRandomNumberGenerator _, CancellationToken _) => SumAll(xs),
                Space, SingleObjective.Minimize),
            FuncProblem.Create<RealVector, BoundedRealVectorSearchSpace>(SumAll, Space, SingleObjective.Minimize)
        ];

        foreach (var problem in problems)
            EvaluateBatch(problem).ShouldBe([3.0, 7.0]);
    }

    private static IReadOnlyList<ObjectiveVector> SumAll(IReadOnlyList<RealVector> candidates)
    {
        return [.. candidates.Select(candidate => (ObjectiveVector)candidate.Sum())];
    }

    private static IReadOnlyList<ObjectiveVector> EvaluateBatch(FuncProblem<RealVector, BoundedRealVectorSearchSpace> problem)
    {
        return problem.Evaluate(
            [new RealVector(1.0, 2.0), new RealVector(3.0, 4.0)], RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);
    }

    private static double Sum(RealVector candidate) => candidate.Sum();

    private static ObjectiveVector Evaluate(FuncProblem<RealVector, BoundedRealVectorSearchSpace> problem) =>
        problem.Evaluate(new RealVector(1.0, 2.0), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);

    private sealed class NumberOrVector
    {
        public static implicit operator double(NumberOrVector _) => 1.0;
        public static implicit operator ObjectiveVector(NumberOrVector _) => new(2.0);
    }
}
