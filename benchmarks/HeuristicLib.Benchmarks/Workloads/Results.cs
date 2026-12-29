using System.Collections;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Benchmarks.Workloads;

/// <summary>
/// Names the values that make up each kind of result. It lies with the workloads, so that a base with other library types can
/// use its own version.
/// </summary>
public static class Results
{
    private static readonly Type[] finishedTypes = [typeof(List<>), typeof(ImmutableArray<>), typeof(ValueArray<>)];

    /// <exception cref="NotSupportedException">The type has no rule here. Hashing its name instead would accept any content.</exception>
    public static void Add(this ResultHasher hasher, object? result)
    {
        switch (result)
        {
            case null:
                hasher.AddNull();
                break;
            case double value:
                hasher.Add(value);
                break;
            case int value:
                hasher.Add((long)value);
                break;
            case long value:
                hasher.Add(value);
                break;
            case string value:
                hasher.Add(value);
                break;
            case CountAccumulator counter:
                hasher.Add(counter.CurrentCount);
                break;

            case ExpressionTree tree:
                AddTree(hasher, tree);
                break;
            case CompiledExpression expression:
                AddCompiled(hasher, expression);
                break;
            case RealMatrix matrix:
                hasher.Begin(matrix.Rows);
                for (var row = 0; row < matrix.Rows; row++)
                    hasher.Add(matrix.GetRow(row).ToArray());
                break;

            case EvaluatedCandidate<RealVector> candidate:
                hasher.Add((candidate.Candidate, candidate.ObjectiveVector));
                break;
            case EvaluatedCandidate<Permutation> candidate:
                hasher.Add((candidate.Candidate, candidate.ObjectiveVector));
                break;
            case EvaluatedCandidate<ExpressionTree> candidate:
                hasher.Add((candidate.Candidate, candidate.ObjectiveVector));
                break;

            case CMAEvolutionStrategyState state:
                hasher.Add(state.Population.EvaluatedCandidates);
                hasher.Add((state.GenerationsWithEqualBest, state.StopReason?.ToString()));
                hasher.Add((state.Distribution.Mean, state.Distribution.StepSize, state.Distribution.Scales, state.Distribution.Covariance,
                    state.Distribution.StepSizePath, state.Distribution.CovariancePath));
                break;
            case PopulationState<RealVector> state:
                hasher.Add(state.Population.EvaluatedCandidates);
                break;
            case PopulationState<Permutation> state:
                hasher.Add(state.Population.EvaluatedCandidates);
                break;
            case PopulationState<ExpressionTree> state:
                hasher.Add(state.Population.EvaluatedCandidates);
                break;

            case TraceEntry<BestMedianWorst> entry:
                hasher.Add((entry.Value.Best, entry.Value.Median, entry.Value.Worst));
                break;
            case BestSoFarPoint<RealVector> point:
                hasher.Add((point.Evaluations, point.Value, point.Candidate));
                break;

            // A resolved algorithm shows what it is by running.
            case IAlgorithmExecutor<PopulationState<RealVector>> executor:
                hasher.Add(executor.RunStreamingAsync(RandomNumberGenerator.Create(42)).ToBlockingEnumerable().ToArray());
                break;

            case ITuple tuple:
                AddAll(hasher, Enumerable.Range(0, tuple.Length).Select(i => tuple[i]));
                break;
            case IEnumerable items when IsFinished(items):
                AddAll(hasher, items.Cast<object?>());
                break;
            default:
                throw new NotSupportedException($"{nameof(Results)} has no rule for {result.GetType()}, so results cannot be compared.");
        }
    }

    /// <summary>
    /// Whether the type holds its items. Any other sequence could compute them only when it is read here, after the timing,
    /// and a version that postpones its work would look fast.
    /// </summary>
    private static bool IsFinished(IEnumerable items)
    {
        var type = items.GetType();
        return items is RealVector or Permutation or ObjectiveVector or Array or BestSoFarCurve<RealVector> or Trace<BestMedianWorst>
            || (type.IsGenericType && finishedTypes.Contains(type.GetGenericTypeDefinition()));
    }

    private static void AddAll(ResultHasher hasher, IEnumerable<object?> items)
    {
        object?[] all = [.. items];
        hasher.Begin(all.Length);
        foreach (var item in all)
            hasher.Add(item);
    }

    private static void AddTree(ResultHasher hasher, ExpressionTree tree)
    {
        hasher.Begin(tree.Length);
        foreach (var node in tree.TraversePreOrder())
        {
            hasher.Add(node.Name);
            hasher.Add((long)node.Arity);
            if (node is NumericConstantExpressionNode constant)
                hasher.Add(constant.Value);
            else if (node is VariableExpressionNode variable)
                hasher.Add(variable.VariableName);
        }
    }

    private static void AddCompiled(ResultHasher hasher, CompiledExpression expression)
    {
        hasher.Begin(expression.Length);
        foreach (var part in expression.TraversePreOrder())
        {
            hasher.Add(part.Operation.ToString());
            if (part.TryGetConstantValue(out var value))
                hasher.Add(value);
            else if (part.TryGetVariableReference(out var variable))
                hasher.Add(variable.Name);
        }
    }
}
