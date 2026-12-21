using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Puts the better candidate first in each consecutive pair (0 + 1, 2 + 3, and so on), the same pairs
/// that evolutionary algorithms pass to crossovers. Use this for crossovers that require the better
/// candidate as Parent1. Candidates are compared with the objective's total order. Without one, as for several
/// objectives, a candidate is better only when it Pareto-dominates the other. Equal or mutually nondominated
/// candidates and any unpaired trailing candidate retain their original order.
/// </summary>
public record OrderedParentPairsSelector<TCandidate> : WrappingOperator<Selection, TCandidate>
{
    public OrderedParentPairsSelector([ConfigurationArgument(nameof(ChildOperator))] IOperator<Selection, TCandidate> childSelector)
        : base(childSelector)
    {
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var childSelector = scope.Resolve(ChildOperator);
        return new Executor(childSelector, scope.Problem);
    }

    private sealed class Executor(ISelectionExecutor<TCandidate> childSelector, IProblem problem)
        : SelectionExecutor<TCandidate>
    {
        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(
            IReadOnlyList<EvaluatedCandidate<TCandidate>> population, int count, IRandomNumberGenerator random)
        {
            var selected = childSelector.Select(population, count, random);
            var objective = problem.Objective;

            EvaluatedCandidate<TCandidate>[]? ordered = null;
            for (var i = 0; i + 1 < selected.Count; i += 2)
            {
                var first = selected[i];
                var second = selected[i + 1];
                if (second.ObjectiveVector.IsBetterThan(first.ObjectiveVector, objective))
                {
                    ordered ??= selected.ToArray();
                    ordered[i] = second;
                    ordered[i + 1] = first;
                }
            }

            return ordered ?? selected;
        }
    }
}

public static class OrderedParentPairsSelector
{
    public static OrderedParentPairsSelector<TCandidate> Create<TCandidate>(IOperator<Selection, TCandidate> selector) => new(selector);
}

public static class OrderedParentPairsSelectorExtensions
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        public OrderedParentPairsSelector<TCandidate> OrderedParentPairs() => OrderedParentPairsSelector.Create(selector);
    }
}
