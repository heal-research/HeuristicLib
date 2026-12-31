using System.Globalization;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>States which arrays a method of the user takes and gives, such as two vectors of the same length for one number.</summary>
/// <remarks>
/// <para>
/// A rule describes one row. The arrays that the method receives have one more dimension in front, which counts the rows.
/// </para>
/// <para>
/// Each dimension is a fixed length or a name. A name stands for any length, but for the same one everywhere in a call.
/// The shape <c>[]</c> is a single value.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var n = ArrayShapeRule.Variable("n");
/// var dot = ArrayShapeRule.From([n], [n]).To([]);
/// </code>
/// </example>
public sealed record ArrayShapeRule
{
    private ArrayShapeRule(ValueArray<ValueArray<Dimension>> inputs, ValueArray<Dimension> output)
    {
        Inputs = inputs;
        Output = output;
    }

    internal ValueArray<ValueArray<Dimension>> Inputs { get; }

    internal ValueArray<Dimension> Output { get; }

    /// <summary>Names a length that the inputs of each call decide.</summary>
    public static Dimension Variable(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Dimension(name, length: 0);
    }

    /// <summary>States the shape of the only input. <see cref="InputShapes.To"/> completes the rule.</summary>
    public static InputShapes From(ValueArray<Dimension> input) => new([input]);

    /// <summary>States the shapes of two inputs. <see cref="InputShapes.To"/> completes the rule.</summary>
    public static InputShapes From(ValueArray<Dimension> first, ValueArray<Dimension> second) => new([first, second]);

    /// <summary>States the shapes of three inputs. <see cref="InputShapes.To"/> completes the rule.</summary>
    public static InputShapes From(ValueArray<Dimension> first, ValueArray<Dimension> second, ValueArray<Dimension> third)
    {
        return new([first, second, third]);
    }

    /// <summary>States the shapes of four inputs. <see cref="InputShapes.To"/> completes the rule.</summary>
    public static InputShapes From(
        ValueArray<Dimension> first, ValueArray<Dimension> second, ValueArray<Dimension> third, ValueArray<Dimension> fourth)
    {
        return new([first, second, third, fourth]);
    }

    /// <summary>Returns the rule as text, such as <c>([n], [n]) to []</c>.</summary>
    public override string ToString() => $"({string.Join(", ", Inputs)}) to {Output}";

    /// <summary>Returns whether the inputs of a call fit, and the shape of its result.</summary>
    internal bool TryGetOutput(ReadOnlySpan<ArrayShape> inputs, out ArrayShape output)
    {
        output = default;
        var lengths = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < inputs.Length; i++)
        {
            if (inputs[i].Rank != Inputs[i].Count)
                return false;

            for (var axis = 0; axis < inputs[i].Rank; axis++)
            {
                var dimension = Inputs[i][axis];
                var length = inputs[i][axis];
                if (dimension.Name is not null)
                    lengths.TryAdd(dimension.Name, length);
                if (length != dimension.GetLength(lengths))
                    return false;
            }
        }

        return ArrayShape.TryCreate([.. Output.Select(dimension => dimension.GetLength(lengths))], out output);
    }

    /// <summary>One dimension of an array: a name from <see cref="Variable"/> or a fixed length, written as a number.</summary>
    public readonly record struct Dimension
    {
        private readonly int fixedLength;

        internal Dimension(string? name, int length)
        {
            Name = name;
            fixedLength = length;
        }

        internal string? Name { get; }

        /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
        public static implicit operator Dimension(int length)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            return new Dimension(name: null, length);
        }

        public override string ToString() => Name ?? fixedLength.ToString(CultureInfo.InvariantCulture);

        internal int GetLength(Dictionary<string, int> lengths) => Name is null ? fixedLength : lengths[Name];
    }

    /// <summary>The first half of a rule, which <see cref="To"/> completes.</summary>
    public sealed record InputShapes
    {
        private readonly ValueArray<ValueArray<Dimension>> shapes;

        internal InputShapes(ValueArray<ValueArray<Dimension>> shapes)
        {
            this.shapes = shapes;
        }

        /// <summary>States the shape of the result.</summary>
        /// <exception cref="ArgumentException">The result has a named length that no input has.</exception>
        public ArrayShapeRule To(ValueArray<Dimension> output)
        {
            var names = shapes.SelectMany(shape => shape).Select(dimension => dimension.Name);
            var unknown = output.Select(dimension => dimension.Name).Except(names.Append(null)).FirstOrDefault();
            if (unknown is not null)
                throw new ArgumentException($"The result has the length '{unknown}', which no input has.", nameof(output));

            return new ArrayShapeRule(shapes, output);
        }
    }
}
