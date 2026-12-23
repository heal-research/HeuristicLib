using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Usage;

/// <summary>
/// Defining a problem from one evaluation function. The same <c>Create</c> call takes a function that returns one
/// objective value and one that returns several, and infers the candidate and search space types from its arguments.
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

    private static double Sum(RealVector candidate) => candidate.Sum();

    private static ObjectiveVector Evaluate(FuncProblem<RealVector, BoundedRealVectorSearchSpace> problem) =>
        problem.Evaluate(new RealVector(1.0, 2.0), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);

    private sealed class NumberOrVector
    {
        public static implicit operator double(NumberOrVector _) => 1.0;
        public static implicit operator ObjectiveVector(NumberOrVector _) => new(2.0);
    }
}
