using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class CompositionCancellationTests
{
    private static readonly Dictionary<string, Func<IOperator<Mutation, RealVector>, IOperator<Mutation, RealVector>>> Compositions = new()
    {
        ["then"] = canceling => canceling.Then(new Unreachable()),
        ["mutated"] = canceling => canceling.TransformWith(new Unreachable()),
        ["refined"] = canceling => canceling.TransformWith(new Unreachable().AsRefiner()),
        ["conditional"] = canceling => canceling.AppliedIf(new OutsideSearchSpaceCondition<RealVector>(), otherwise: new Unreachable()),
        ["improvement check"] = canceling => canceling.CheckedForImprovement(new FailsOnChangedCandidates())
    };

    public static TheoryData<string> Names => [.. Compositions.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void CancellationDuringOneStep_SkipsTheNextOne(string name)
    {
        using var cancellation = new CancellationTokenSource();
        var scope = ResolutionScope.Create(cancellation.Token)
            .For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(Problem);
        var mutator = scope.Resolve(Compositions[name](new Canceling(cancellation)));

        Should.Throw<OperationCanceledException>(() => mutator.Mutate(Vectors(8, 1), Rng()));
    }

    private sealed record Canceling(CancellationTokenSource Cancellation) : StatelessMutator<RealVector>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
        {
            Cancellation.Cancel();
            return [.. parents.Select(_ => new RealVector(0.5))];
        }
    }

    private sealed record Unreachable : StatelessMutator<RealVector>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random) =>
            throw new InvalidOperationException("The run was canceled before this step.");
    }

    private sealed record FailsOnChangedCandidates : SingleCandidateEvaluator<RealVector>
    {
        public override ObjectiveVector EvaluateCandidate(RealVector candidate, IRandomNumberGenerator random) =>
            candidate[0] == 0.5 ? throw new InvalidOperationException("The run was canceled before this step.") : 0;
    }
}
