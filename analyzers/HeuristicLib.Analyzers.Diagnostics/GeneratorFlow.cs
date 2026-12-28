using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>
/// Follows the control flow of one function body from each call that receives a generator to the calls that can receive
/// the same generator afterwards. Assigning the generator's variable ends the search.
/// </summary>
internal sealed class GeneratorFlow
{
    private readonly ControlFlowGraph graph;
    private readonly ForkingCalls calls;
    private readonly Action<GeneratorUse, GeneratorUse?> report;
    private readonly CancellationToken cancellationToken;

    // The compiler splits an expression that contains a branch and keeps its evaluated parts in captures.
    private readonly ILookup<CaptureId, IOperation> captures;

    // What each block does with generators, in evaluation order: a use, or the path that an assignment writes.
    private readonly List<(GeneratorUse? Use, GeneratorPath? Written)>[] steps;

    internal GeneratorFlow(ControlFlowGraph graph, ForkingCalls calls, Action<GeneratorUse, GeneratorUse?> report, CancellationToken cancellationToken)
    {
        this.graph = graph;
        this.calls = calls;
        this.report = report;
        this.cancellationToken = cancellationToken;
        captures = graph.Blocks.SelectMany(static block => block.Operations).OfType<IFlowCaptureOperation>()
            .ToLookup(static capture => capture.Id, static capture => capture.Value);
        steps = [.. graph.Blocks.Select(block => Operations(block).SelectMany(Steps).ToList())];
    }

    /// <summary>Reports the reused generators of this function and its local functions.</summary>
    internal void Check()
    {
        foreach (var function in graph.LocalFunctions)
            new GeneratorFlow(graph.GetLocalFunctionControlFlowGraph(function, cancellationToken), calls, report, cancellationToken).Check();

        var reached = steps.SelectMany((list, block) => list.SelectMany((step, index) => step.Use is GeneratorUse use
            ? FindUses(use.Path, block, index + 1).Select(later => (Earlier: use, Later: later))
            : []))
            .Where(static pair => pair.Earlier != pair.Later || !RunsOnce(pair.Later));
        // The earliest use in the source explains a reuse best. A call that only reaches itself is repeated.
        foreach (var reuse in reached.GroupBy(static pair => pair.Later, static pair => pair.Earlier))
        {
            var earlier = reuse.Where(use => Position(use) < Position(reuse.Key)).OrderBy(Position).FirstOrDefault();
            report(reuse.Key, earlier ?? (reuse.Contains(reuse.Key) ? null : reuse.First()));
        }
    }

    // variable ??= call(...) skips the call once the variable has a value.
    private static bool RunsOnce(GeneratorUse use)
    {
        return use.Argument.Syntax.Ancestors().TakeWhile(static node => node is not (StatementSyntax or AnonymousFunctionExpressionSyntax))
            .Any(static node => node.IsKind(SyntaxKind.CoalesceAssignmentExpression));
    }

    private static int Position(GeneratorUse use) => use.Argument.Syntax.SpanStart;

    // Operands are evaluated before the operation that consumes them. A generated expression can nest deeper than the call stack.
    private static Stack<IOperation> Operations(BasicBlock block)
    {
        var pending = new Stack<IOperation>(block.Operations);
        if (block.BranchValue is IOperation branchValue)
            pending.Push(branchValue);
        var operandsFirst = new Stack<IOperation>();
        while (pending.Count > 0)
        {
            var operation = pending.Pop();
            operandsFirst.Push(operation);
            foreach (var child in operation.ChildOperations)
                pending.Push(child);
        }
        return operandsFirst;
    }

    private IEnumerable<(GeneratorUse?, GeneratorPath?)> Steps(IOperation operation)
    {
        var used = operation switch
        {
            IInvocationOperation call when calls.MayFork(call.TargetMethod) => call.Arguments.Where(calls.IsGenerator)
                .SelectMany(argument => DistinctPaths(argument.Value).Select(path => new GeneratorUse(path, argument, call.TargetMethod))),
            IFlowAnonymousFunctionOperation function => UsesFromOutside(function),
            _ => []
        };
        return used.Select(static use => ((GeneratorUse?)use, (GeneratorPath?)null))
            .Concat(GeneratorPath.AssignedBy(operation).SelectMany(Paths).Select(static path => ((GeneratorUse?)null, (GeneratorPath?)path)));
    }

    // A delegate counts where it is created, because the analyzer does not know when it runs.
    private IEnumerable<GeneratorUse> UsesFromOutside(IFlowAnonymousFunctionOperation function)
    {
        var flow = new GeneratorFlow(graph.GetAnonymousFunctionControlFlowGraph(function, cancellationToken), calls, report, cancellationToken);
        flow.Check();
        // A generator that the function assigns before the call does not come from outside.
        var outside = flow.steps.SelectMany(static list => list).Select(static step => step.Use).OfType<GeneratorUse>().Distinct()
            .Where(use => !use.Path.StartsIn(function.Symbol) && flow.FindUses(use.Path, 0, 0).Contains(use)).ToArray();
        if (function.Parent?.Parent is IArgumentOperation { Parent: IInvocationOperation call } && calls.RepeatsDelegates(call.TargetMethod))
        {
            foreach (var use in outside.Where(static use => !RunsOnce(use)))
                report(use, null);
        }
        return outside;
    }

    private IEnumerable<GeneratorPath> Paths(IOperation value)
    {
        // Branches of a concrete generator type are captured first and then converted to the parameter's type.
        while (value is IConversionOperation { OperatorMethod: null } conversion)
            value = conversion.Operand;
        if (value is IFlowCaptureReferenceOperation capture)
            return captures[capture.Id].SelectMany(Paths);
        return GeneratorPath.Of(value) is GeneratorPath path ? [path] : [];
    }

    // Several branches of one argument can read the same generator.
    private IEnumerable<GeneratorPath> DistinctPaths(IOperation value)
    {
        var paths = Paths(value).ToArray();
        return paths.Where((path, index) => !paths.Take(index).Any(path.IsSame));
    }

    // Finds the uses of a generator that a position can reach before the generator is assigned.
    private List<GeneratorUse> FindUses(GeneratorPath path, int start, int index)
    {
        var found = new List<GeneratorUse>();
        var visited = new HashSet<int>();
        var pending = new Stack<(int Block, int From)>([(start, index)]);
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (block, from) = pending.Pop();
            var assigned = false;
            foreach (var (use, written) in steps[block].Skip(from))
            {
                assigned = written?.Covers(path) == true;
                if (assigned)
                    break;
                if (use?.Path.IsSame(path) == true)
                    found.Add(use);
            }
            if (assigned)
                continue;
            foreach (var branch in new[] { graph.Blocks[block].ConditionalSuccessor, graph.Blocks[block].FallThroughSuccessor })
            {
                if (branch?.Destination is BasicBlock next && visited.Add(next.Ordinal))
                    pending.Push((next.Ordinal, 0));
            }
        }
        return found;
    }
}
