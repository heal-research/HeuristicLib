using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Identifies one node occurrence and its path within a particular <see cref="ExpressionTree"/>.</summary>
/// <remarks>
/// Use expression points to target immutable edits through <see cref="ExpressionTree"/>. A point distinguishes
/// occurrences even when multiple parts of a tree reference the same <see cref="ExpressionNode"/> instance.
/// </remarks>
public sealed class ExpressionPoint
{
    private readonly int childIndex;

    internal ExpressionPoint(ExpressionTree tree, ExpressionNode node, ExpressionPoint? parent, int childIndex)
    {
        Tree = tree;
        Node = node;
        Parent = parent;
        this.childIndex = childIndex;
        Depth = parent is null ? 0 : parent.Depth + 1;
    }

    public ExpressionTree Tree { get; }
    public ExpressionNode Node { get; }
    public ExpressionPoint? Parent { get; }
    public int Depth { get; }
    public bool IsRoot => Parent is null;
    public int? ChildIndex => IsRoot ? null : childIndex;
    internal int ChildIndexValue => childIndex;

    public ExpressionPoint Child(int index)
    {
        var child = Node.GetChild(index);
        return new ExpressionPoint(Tree, child, this, index);
    }

    public IEnumerable<ExpressionPoint> TraverseChildren()
    {
        for (var i = 0; i < Node.Arity; i++)
            yield return Child(i);
    }

    public IEnumerable<ExpressionPoint> TraversePreOrder()
    {
        var open = new Stack<ExpressionPoint>([this]);
        while (open.TryPop(out var point))
        {
            yield return point;
            for (var i = point.Node.Arity - 1; i >= 0; i--)
                open.Push(point.Child(i));
        }
    }

    public IEnumerable<ExpressionPoint> TraversePostOrder()
    {
        var open = new Stack<(ExpressionPoint Point, int NextChild)>([(this, 0)]);
        while (open.TryPop(out var entry))
        {
            var (point, nextChild) = entry;
            if (nextChild == point.Node.Arity)
            {
                yield return point;
                continue;
            }

            open.Push((point, nextChild + 1));
            open.Push((point.Child(nextChild), 0));
        }
    }

    public IEnumerable<ExpressionPoint> TraverseBreadthFirst()
    {
        var pending = new Queue<ExpressionPoint>();
        pending.Enqueue(this);
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            yield return current;

            for (var i = 0; i < current.Node.Arity; i++)
                pending.Enqueue(current.Child(i));
        }
    }

    /// <inheritdoc cref="ExpressionTree.Replace(ExpressionPoint, ExpressionTree)"/>
    public ExpressionTree ReplaceWith(ExpressionTree replacement) => Tree.Replace(this, replacement);

    /// <inheritdoc cref="ExpressionTree.Replace(ExpressionPoint, ExpressionPoint)"/>
    public ExpressionTree ReplaceWith(ExpressionPoint donor) => Tree.Replace(this, donor);

    /// <summary>Returns the occurrence and its descendants as an expression of its own, with the current values of the parameters it uses.</summary>
    public ExpressionTree ToExpression() => IsRoot ? Tree : Tree.Extract(Node);

    /// <summary>
    /// Returns the adjustable numbers of this occurrence without those of its children: the value of an occurrence of a
    /// parameter, or the values inside an occurrence of a defined function, also if other occurrences share them.
    /// </summary>
    public ValueArray<ExpressionParameter> GetParameters()
    {
        var count = Node switch
        {
            ParameterizedFunctionNode occurrence => occurrence.LocalValues.Count,
            { Symbol: ParameterSymbol } => 1,
            _ => Node.Symbol.SharedDeclarations.Count
        };
        var parameters = new ParameterList(Tree);
        return parameters.Entries.Skip(parameters.GetFirstIndex(GetPosition())).Take(count).ToValueArray();
    }

    /// <summary>Returns the parameter that this occurrence of a defined function declares, or the shared parameter it is an occurrence of.</summary>
    /// <remarks>
    /// A function that shares its parameters has them under their full name, such as <c>line[slope]</c>. A parameter of a function that the
    /// defined function calls in turn is only part of <see cref="GetParameters"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">The occurrence has no parameter of this name.</exception>
    public ExpressionParameter GetParameter(string name) =>
        TryGetParameter(name, out var parameter) ? parameter : throw new ArgumentException($"This occurrence of '{Node.Name}' has no parameter '{name}'.", nameof(name));

    /// <summary>Returns the parameter of type <see cref="int"/> or <see cref="double"/>.</summary>
    /// <inheritdoc cref="GetParameter(string)"/>
    /// <exception cref="ArgumentException">The occurrence has no parameter of this name and type.</exception>
    public ExpressionParameter<T> GetParameter<T>(string name)
        where T : struct, INumber<T>, IMinMaxValue<T> =>
        GetParameter(name).As<T>();

    public bool TryGetParameter(string name, [NotNullWhen(true)] out ExpressionParameter? parameter)
    {
        parameter = GetParameters()
            .Where((entry, slot) => !IsNested(slot) && string.Equals(entry.Name, name, StringComparison.Ordinal))
            .FirstOrDefault();
        return parameter is not null;
    }

    private bool IsNested(int slot) => Node.Symbol is FunctionSymbol function && function.LocalParameters[slot].IsNested;

    /// <summary>Returns the number of nodes before this one in the order from the root.</summary>
    internal int GetPosition()
    {
        var position = 0;
        for (var current = this; current.Parent is ExpressionPoint parent; current = parent)
        {
            position++;
            for (var i = 0; i < current.childIndex; i++)
                position += parent.Node.GetChild(i).Length;
        }

        return position;
    }

    public ExpressionPoint Rebind(ExpressionTree tree)
    {
        Span<int> childIndices = StackAllocation.Fits<int>(Depth) ? stackalloc int[Depth] : new int[Depth];
        var current = this;
        for (var i = Depth - 1; i >= 0; i--)
        {
            childIndices[i] = current.childIndex;
            current = current.Parent!;
        }

        var rebound = tree.RootPoint;
        foreach (var index in childIndices)
            rebound = rebound.Child(index);

        return rebound;
    }
}
