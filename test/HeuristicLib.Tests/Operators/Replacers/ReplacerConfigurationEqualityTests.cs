using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Replacers;

public class ReplacerConfigurationEqualityTests
{
    [Fact]
    public void WrappingReplacer_ExposesConfiguredChildReplacer()
    {
        var child = new OffsetReplacer(1);

        new IdentityReplacer(child).ChildOperator.ShouldBeSameAs(child);
    }

    [Fact]
    public void ParetoCrowdingReplacer_WithReconfiguredSetting_IsNotEqual()
    {
        var left = new ParetoCrowdingReplacer<int>(false);
        var right = left with { DominateOnEqualities = true };

        left.ShouldNotBe(right);
        right.DominateOnEqualities.ShouldBeTrue();
    }

    private sealed record OffsetReplacer(int Offset) : StatelessReplacer<int, DummySearchSpace<int>>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Replace(IReadOnlyList<EvaluatedCandidate<int>> previousPopulation, IReadOnlyList<EvaluatedCandidate<int>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            previousPopulation.Concat(offspringPopulation).Skip(Offset).Take(count).ToArray();
    }

    internal sealed record FirstOfReplacer
        : MultiOperator<Replacement, int>
    {
        public FirstOfReplacer(IReadOnlyList<IOperator<Replacement, int>> childReplacers)
            : base(childReplacers)
        {
        }

        protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
            ResolutionScope<int, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
        {
            ImmutableArray<IReplacementExecutor<int>> childOperators = [.. ChildOperators.Select(child => scope.Resolve(child))];
            return new Executor(childOperators);
        }

        private sealed class Executor(ImmutableArray<IReplacementExecutor<int>> childReplacers)
            : ReplacementExecutor<int>
        {
            public override IReadOnlyList<EvaluatedCandidate<int>> Replace(IReadOnlyList<EvaluatedCandidate<int>> previousPopulation, IReadOnlyList<EvaluatedCandidate<int>> offspringPopulation, int count, IRandomNumberGenerator random) =>
                childReplacers[0].Replace(previousPopulation, offspringPopulation, count, random);
        }
    }
    private sealed record IdentityReplacer : WrappingOperator<Replacement, int>
    {
        public IdentityReplacer(IOperator<Replacement, int> child) : base(child)
        {
        }

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope) => scope.ResolveOperator(ChildOperator);
    }

}
