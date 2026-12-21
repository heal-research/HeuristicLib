using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

/// <summary>
/// Pins the child slot of the selector topology bases: the configured children are publicly inspectable and the
/// child collection compares by ordered structural equality rather than by array reference.
/// </summary>
public class SelectorConfigurationEqualityTests
{
    [Fact]
    public void WrappingSelector_ExposesConfiguredChildSelector()
    {
        var childSelector = new RangeSelector(1);

        var selector = childSelector.DistinctParentPairs(maximumAttempts: 3);

        selector.ChildOperator.ShouldBeSameAs(childSelector);
    }

    [Fact]
    public void MultiSelectorTopologies_WithEqualChildSelectors_AreNotEqualAcrossTypes()
    {
        var chooseOne = ChoosePerInvocationOperator.Create(new RangeSelector(1), new RangeSelector(2));
        var firstOf = new FirstOfSelector([new RangeSelector(1), new RangeSelector(2)]);

        chooseOne.ShouldNotBe<object>(firstOf);
    }

    /// <summary>
    /// Operators whose children carry a specific role declare those children themselves instead of deriving from a
    /// multi base, so their equality comes from the named properties rather than from an ordered child collection.
    /// </summary>
    [Fact]
    public void RoleBearingChildren_WithEqualChildSelectors_IsEqual()
    {
        var left = GenderSpecificSelector.Create(new RangeSelector(1), new RangeSelector(2));
        var right = GenderSpecificSelector.Create(new RangeSelector(1), new RangeSelector(2));

        left.ShouldBe(right);
        left.GetHashCode().ShouldBe(right.GetHashCode());
    }

    [Fact]
    public void RoleBearingChildren_WithSwappedChildSelectors_IsNotEqual()
    {
        var left = GenderSpecificSelector.Create(new RangeSelector(1), new RangeSelector(2));
        var right = GenderSpecificSelector.Create(new RangeSelector(2), new RangeSelector(1));

        left.ShouldNotBe(right);
    }

    [Fact]
    public void WrappingSelector_WithEqualChildSelector_IsEqual()
    {
        var left = new RangeSelector(1).DistinctParentPairs(maximumAttempts: 3);
        var right = new RangeSelector(1).DistinctParentPairs(maximumAttempts: 3);

        left.ShouldBe(right);
        left.GetHashCode().ShouldBe(right.GetHashCode());
    }

    [Fact]
    public void WrappingSelector_WithDifferentChildSelector_IsNotEqual()
    {
        var left = new RangeSelector(1).DistinctParentPairs(maximumAttempts: 3);
        var right = new RangeSelector(2).DistinctParentPairs(maximumAttempts: 3);

        left.ShouldNotBe(right);
    }

    [Fact]
    public void EliteSelector_WithDifferentChildSelector_IsNotEqual()
    {
        var left = new RangeSelector(1).CombinedWithElites(2);
        var right = new RangeSelector(2).CombinedWithElites(2);

        left.ShouldNotBe(right);
    }











    [Fact]
    public void NestedSelectorComposition_WithEqualParts_IsEqual()
    {
        var left = ChoosePerInvocationOperator.Create(new RangeSelector(1).CombinedWithElites(2), new RangeSelector(2));
        var right = ChoosePerInvocationOperator.Create(new RangeSelector(1).CombinedWithElites(2), new RangeSelector(2));

        left.ShouldBe(right);
        left.GetHashCode().ShouldBe(right.GetHashCode());
    }

    [Fact]
    public void NestedSelectorComposition_WithDifferentNestedChildSelector_IsNotEqual()
    {
        var left = ChoosePerInvocationOperator.Create(new RangeSelector(1).CombinedWithElites(2), new RangeSelector(2));
        var right = ChoosePerInvocationOperator.Create(new RangeSelector(9).CombinedWithElites(2), new RangeSelector(2));

        left.ShouldNotBe(right);
    }

    private sealed record RangeSelector(int Offset) : StatelessSelector<int, DummySearchSpace<int>>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            population.Skip(Offset).Take(count).ToArray();
    }

    internal sealed record FirstOfSelector
        : MultiOperator<Selection, int>
    {
        public FirstOfSelector(IReadOnlyList<IOperator<Selection, int>> childSelectors)
            : base(childSelectors)
        {
        }

        protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
            ResolutionScope<int, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
        {
            ImmutableArray<ISelectionExecutor<int>> childOperators = [.. ChildOperators.Select(child => scope.Resolve(child))];
            return new Executor(childOperators);
        }

        private sealed class Executor(ImmutableArray<ISelectionExecutor<int>> childSelectors)
            : SelectionExecutor<int>
        {
            public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, int count, IRandomNumberGenerator random) =>
                childSelectors[0].Select(population, count, random);
        }
    }
}
