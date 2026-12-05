using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.TestSupport;

/// <summary>Builds executors to check the configuration checks of <c>CreateExecutor</c>.</summary>
internal static class ExecutorConstruction
{
    internal static BoundedRealVectorSearchSpace RealVectorSpace { get; } = new(2, -5.0, 5.0);

    internal static FuncProblem<RealVector, BoundedRealVectorSearchSpace> RealVectorProblem(ObjectiveDirections objective)
    {
        return FuncProblem.Create(static (RealVector candidate) => candidate[0], RealVectorSpace, objective);
    }

    internal static void BuildAlgorithm<TSearchState>(IAlgorithm<RealVector> algorithm, ObjectiveDirections objective)
        where TSearchState : class, ISearchState
    {
        ResolutionScope.Create()
            .Resolve<RealVector, BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>, TSearchState>(algorithm, RealVectorProblem(objective));
    }

    /// <summary>Asserts that building succeeds, or that it fails with a message naming the rejected rule.</summary>
    internal static void ShouldBuildOnlyWhen(bool builds, Action build, string rejectionMessagePart)
    {
        if (builds)
        {
            Should.NotThrow(build);
        }
        else
        {
            Should.Throw<InvalidOperationException>(build).Message.ShouldContain(rejectionMessagePart);
        }
    }
}
