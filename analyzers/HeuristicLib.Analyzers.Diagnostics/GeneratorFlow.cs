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
    private readonly GeneratorBody body;
    private readonly CancellationToken cancellationToken;

    // The compiler splits an expression that contains a branch and keeps its evaluated parts in captures.
    private readonly ILookup<CaptureId, IOperation> captures;

    // The methods that receive a captured value as an argument. Only a delegate next to a branch needs them.
    private readonly Lazy<ILookup<CaptureId, IMethodSymbol>> receivers;

    // What each block does with generators, in evaluation order: a use, or the path that an assignment writes.
    private readonly List<(GeneratorUse? Use, GeneratorPath? Written)>[] steps;

    private readonly (GeneratorUse Use, int Block, int Index)[] uses;

    /// <summary>The uses of generators that the function receives from its caller or reads from outside.</summary>
    private readonly GeneratorUse[] received;

    internal GeneratorFlow(ControlFlowGraph graph, GeneratorBody body)
    {
        this.graph = graph;
        this.body = body;
        cancellationToken = body.CancellationToken;
        captures = graph.Blocks.SelectMany(static block => block.Operations).OfType<IFlowCaptureOperation>()
            .ToLookup(static capture => capture.Id, static capture => capture.Value);
        receivers = new(() => graph.Blocks.SelectMany(static block => block.BranchValue is IOperation branchValue ? block.Operations.Add(branchValue) : block.Operations)
            .SelectMany(static operation => operation.DescendantsAndSelf()).OfType<IInvocationOperation>()
            .SelectMany(static call => call.Arguments, static (call, argument) => (call.TargetMethod, Value: Unconverted(argument.Value)))
            .Where(static argument => argument.Value is IFlowCaptureReferenceOperation)
            .ToLookup(static argument => ((IFlowCaptureReferenceOperation)argument.Value).Id, static argument => argument.TargetMethod));
        steps = [.. graph.Blocks.Select(static _ => new List<(GeneratorUse?, GeneratorPath?)>())];
        foreach (var block in graph.Blocks)
        {
            foreach (var operation in block.Operations)
                Collect(operation, steps[block.Ordinal]);
            if (block.BranchValue is IOperation branchValue)
                Collect(branchValue, steps[block.Ordinal]);
        }
        uses = [.. steps.SelectMany((list, block) => list.Select((step, index) => (Use: step.Use!, Block: block, Index: index)))
            .Where(static step => step.Use is not null)];
        // A generator that the function assigns before the call does not come from outside.
        received = [.. uses.Select(static use => use.Use).Distinct().Where(use => FindUses(use.Path, null, 0, 0).Contains(use))];
    }

    /// <summary>Reports the reused generators of this function and its local functions.</summary>
    internal void Check()
    {
        foreach (var function in graph.LocalFunctions)
            body.LocalFunction(function, graph)?.Check();

        // The earliest use in the source explains a reuse best. A call that only reaches itself is repeated.
        var reached = uses.SelectMany(use => FindUses(use.Use.Path, use.Use, use.Block, use.Index + 1).Select(later => (Earlier: use.Use, Later: later)))
            .Where(pair => pair.Earlier != pair.Later || !RunsOnce(pair.Later, graph.OriginalOperation.Syntax));
        foreach (var reuse in reached.GroupBy(static pair => pair.Later, static pair => pair.Earlier))
        {
            var earlier = reuse.Where(use => Position(use) < Position(reuse.Key)).OrderBy(Position).FirstOrDefault();
            body.Report(reuse.Key, earlier ?? (reuse.Contains(reuse.Key) ? null : reuse.First()));
        }
    }

    /// <summary>Returns whether a call that the function makes may fork the generator it receives as this parameter.</summary>
    internal bool MayFork(IParameterSymbol parameter)
    {
        return received.Any(use => use.Path.IsVariable && SymbolEqualityComparer.Default.Equals(use.Path.Root, parameter));
    }

    private static int Position(GeneratorUse use) => use.Argument.Syntax.SpanStart;

    // Operands are evaluated before the operation that consumes them. A generated expression can nest deeper than the call stack.
    private void Collect(IOperation root, List<(GeneratorUse?, GeneratorPath?)> block)
    {
        var pending = new Stack<IOperation>([root]);
        var operandsFirst = new Stack<IOperation>();
        while (pending.Count > 0)
        {
            var operation = pending.Pop();
            operandsFirst.Push(operation);
            foreach (var child in operation.ChildOperations)
                pending.Push(child);
        }
        foreach (var operation in operandsFirst)
            CollectStep(operation, block);
    }

    private void CollectStep(IOperation operation, List<(GeneratorUse?, GeneratorPath?)> block)
    {
        switch (operation)
        {
            case IInvocationOperation call:
                CollectCall(call, block);
                CollectAssigned(call, block);
                break;
            case IMethodReferenceOperation { Method.MethodKind: MethodKind.LocalFunction } reference when IsPassedToCall(reference):
                if (body.LocalFunction(reference.Method.OriginalDefinition, graph) is GeneratorFlow referenced)
                    CollectDelegate(reference, reference.Method.OriginalDefinition, referenced, block);
                break;
            case IAssignmentOperation or IObjectCreationOperation:
                CollectAssigned(operation, block);
                break;
            case IDeclarationPatternOperation { DeclaredSymbol: ISymbol variable }:
                block.Add((null, GeneratorPath.Of(variable)));
                break;
            case IRecursivePatternOperation { DeclaredSymbol: ISymbol variable }:
                block.Add((null, GeneratorPath.Of(variable)));
                break;
            case IFlowAnonymousFunctionOperation function:
                var anonymous = new GeneratorFlow(graph.GetAnonymousFunctionControlFlowGraph(function, cancellationToken), body);
                anonymous.Check();
                CollectDelegate(function, function.Symbol, anonymous, block);
                break;
        }
    }

    private void CollectAssigned(IOperation operation, List<(GeneratorUse?, GeneratorPath?)> block)
    {
        block.AddRange(GeneratorPath.AssignedBy(operation).SelectMany(Paths).Select(static path => ((GeneratorUse?)null, (GeneratorPath?)path)));
    }

    private void CollectCall(IInvocationOperation call, List<(GeneratorUse?, GeneratorPath?)> block)
    {
        var method = call.TargetMethod.OriginalDefinition;
        var mayFork = body.Calls.MayFork(call.TargetMethod);
        var helper = mayFork ? null : body.Helper(method, graph);
        foreach (var argument in call.Arguments.Where(body.Calls.IsGenerator))
        {
            if (mayFork || helper?.MayFork(Implemented(argument.Parameter!.OriginalDefinition)) == true)
                block.AddRange(DistinctPaths(argument.Value).Select(path => ((GeneratorUse?)new GeneratorUse(path, argument, call.TargetMethod), (GeneratorPath?)null)));
        }

        if (helper is null || method.MethodKind != MethodKind.LocalFunction)
            return;
        // A local function shares the variables around it, so its calls and assignments happen where it is called.
        block.AddRange(helper.ReceivedFromOutside(method).Select(static use => ((GeneratorUse?)use, (GeneratorPath?)null)));
        block.AddRange(helper.steps.SelectMany(static list => list).Select(static step => step.Written).OfType<GeneratorPath>()
            .Distinct().Where(path => !path.StartsIn(method)).Select(static path => ((GeneratorUse?)null, (GeneratorPath?)path)));
    }

    // The body of a partial method uses the parameters of its implementing part.
    private static IParameterSymbol Implemented(IParameterSymbol parameter)
    {
        return parameter.ContainingSymbol is IMethodSymbol { PartialImplementationPart: IMethodSymbol part } ? part.Parameters[parameter.Ordinal] : parameter;
    }

    // Naming a local function does not run it, but a call that receives it may.
    private static bool IsPassedToCall(IMethodReferenceOperation reference)
    {
        return reference.Parent?.Syntax.Parent is ArgumentSyntax { Parent: ArgumentListSyntax };
    }

    private IMethodSymbol? ReceivingMethod(IOperation function)
    {
        return function.Parent?.Parent switch
        {
            IArgumentOperation { Parent: IInvocationOperation call } => call.TargetMethod,
            // A branch in the same or a later argument makes the compiler keep the delegate in a capture.
            IFlowCaptureOperation capture => receivers.Value[capture.Id].FirstOrDefault(),
            _ => null
        };
    }

    // A delegate counts where it is created, because the analyzer does not know when it runs.
    private void CollectDelegate(IOperation function, IMethodSymbol symbol, GeneratorFlow flow, List<(GeneratorUse?, GeneratorPath?)> block)
    {
        var outside = flow.ReceivedFromOutside(symbol);
        block.AddRange(outside.Select(static use => ((GeneratorUse?)use, (GeneratorPath?)null)));

        if (ReceivingMethod(function) is IMethodSymbol method && body.Calls.RepeatsDelegates(method))
        {
            var declaration = symbol.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken);
            foreach (var use in outside.Where(use => !RunsOnce(use, declaration.Parent!)))
                body.Report(use, null);
        }
    }

    private GeneratorUse[] ReceivedFromOutside(IMethodSymbol function) => [.. received.Where(use => !use.Path.StartsIn(function))];

    // variable ??= call(...) skips the call once the variable has a value, unless a repetition inside the scope declares the variable anew.
    private bool RunsOnce(GeneratorUse use, SyntaxNode scope)
    {
        var assignment = use.Argument.Syntax.Ancestors()
            .TakeWhile(static node => node is not (StatementSyntax or AnonymousFunctionExpressionSyntax))
            .OfType<AssignmentExpressionSyntax>().FirstOrDefault(static node => node.IsKind(SyntaxKind.CoalesceAssignmentExpression));
        if (assignment is null || GeneratorPath.Of(body.Model.GetOperation(assignment.Left, cancellationToken)) is not GeneratorPath variable)
            return false;
        return !assignment.Ancestors()
            .Where(static node => node is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax
                or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            .Any(repetition => repetition != scope && scope.Span.Contains(repetition.Span) && variable.IsDeclaredIn(repetition));
    }

    private IEnumerable<GeneratorPath> Paths(IOperation value)
    {
        // Branches of a concrete generator type are captured first and then converted to the parameter's type.
        if (Unconverted(value) is IFlowCaptureReferenceOperation capture)
            return captures[capture.Id].SelectMany(Paths);
        return GeneratorPath.Of(value) is GeneratorPath path ? [path] : [];
    }

    private static IOperation Unconverted(IOperation value)
    {
        while (value is IConversionOperation { OperatorMethod: null } conversion)
            value = conversion.Operand;
        return value;
    }

    // Several branches of one argument can read the same generator.
    private IEnumerable<GeneratorPath> DistinctPaths(IOperation value)
    {
        var paths = Paths(value).Select(body.Resolve).OfType<GeneratorPath>().ToArray();
        return paths.Where((path, index) => !paths.Take(index).Any(path.IsSame));
    }

    // Finds the uses of a generator that a position can reach before the generator is assigned. The position follows a call if there is one.
    private List<GeneratorUse> FindUses(GeneratorPath path, GeneratorUse? call, int start, int index)
    {
        var found = new List<GeneratorUse>();
        var visited = new HashSet<int>();
        var pending = new Stack<int>();
        Follow(start, index);
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = pending.Pop();
            if (visited.Add(next))
                Follow(next, 0);
        }
        return found;

        void Follow(int block, int from)
        {
            // Any operation of a try block can throw, also before the block assigns the generator.
            foreach (var handler in Handlers(graph.Blocks[block]))
                pending.Push(handler);
            foreach (var (later, written) in steps[block].Skip(from))
            {
                if (written?.Covers(path) == true)
                    return;
                if (later?.Path.IsSame(path) == true)
                    found.Add(later);
            }
            foreach (var successor in Successors(graph.Blocks[block], path, call))
                pending.Push(successor);
        }
    }

    private IEnumerable<int> Successors(BasicBlock block, GeneratorPath path, GeneratorUse? call)
    {
        // Once a call that never returns null has run in a?.Evaluate(...) ?? b.Evaluate(...), the right side does not run.
        var isNull = block.BranchValue is IIsNullOperation test && call is not null && IsNonNullResult(test.Operand, call) ? block.ConditionKind : ControlFlowConditionKind.None;
        ControlFlowBranch?[] branches =
        [
            isNull == ControlFlowConditionKind.WhenTrue ? null : block.ConditionalSuccessor,
            isNull == ControlFlowConditionKind.WhenFalse ? null : block.FallThroughSuccessor
        ];
        // A branch out of a try statement runs the finally blocks on its way.
        return branches.OfType<ControlFlowBranch>().Where(branch => !branch.FinallyRegions.Any(region => Assigns(region, path)))
            .Select(static branch => branch.Destination?.Ordinal).OfType<int>();
    }

    // Returns whether every way through the finally block assigns the path.
    private bool Assigns(ControlFlowRegion region, GeneratorPath path)
    {
        var visited = new HashSet<int>();
        var pending = new Stack<int>([region.FirstBlockOrdinal]);
        while (pending.Count > 0)
        {
            var next = pending.Pop();
            if (!visited.Add(next) || steps[next].Any(step => step.Written?.Covers(path) == true))
                continue;
            var block = graph.Blocks[next];
            if (IsEndOfFinally(block.ConditionalSuccessor) || IsEndOfFinally(block.FallThroughSuccessor))
                return false;
            foreach (var successor in Successors(block, path, null))
                pending.Push(successor);
        }
        return true;
    }

    private static bool IsEndOfFinally(ControlFlowBranch? branch) => branch?.Semantics == ControlFlowBranchSemantics.StructuredExceptionHandling;

    private bool IsNonNullResult(IOperation value, GeneratorUse call)
    {
        return value switch
        {
            IFlowCaptureReferenceOperation capture => captures[capture.Id].Any(captured => IsNonNullResult(captured, call)),
            IConversionOperation conversion => IsNonNullResult(conversion.Operand, call),
            _ => value == call.Argument.Parent && call.Method.ReturnNullableAnnotation == NullableAnnotation.NotAnnotated
        };
    }

    private static IEnumerable<int> Handlers(BasicBlock block)
    {
        // The root region of a nested function links to the regions around it, whose blocks belong to another graph.
        for (var region = block.EnclosingRegion; region.Kind != ControlFlowRegionKind.Root; region = region.EnclosingRegion!)
        {
            if (region.Kind != ControlFlowRegionKind.Try)
                continue;
            foreach (var handler in region.EnclosingRegion!.NestedRegions.Where(nested => nested != region))
                yield return handler.FirstBlockOrdinal;
        }
    }
}
