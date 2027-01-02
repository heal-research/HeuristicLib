using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.MachineLearning;

/// <summary>The columns of a table without their values: what a <see cref="DataFrame"/> contains or what a model needs.</summary>
/// <remarks>
/// Two schemas are equal if they list equal columns in the same order. A table matches a schema if it has every listed
/// column with the same element type and shape. It may have more columns, in any order, and any number of rows. A column may
/// list its categories in another order or only some of them, but none that the schema does not list. If the schema has no
/// names for a category column, every category matches.
/// </remarks>
public sealed record DataSchema
{
    /// <exception cref="ArgumentException">Two columns have the same name.</exception>
    public DataSchema(IReadOnlyList<ColumnSchema> columns)
    {
        Columns = columns.ToValueArray();

        var names = new HashSet<string>(StringComparer.Ordinal);
        var duplicate = Columns.FirstOrDefault(column => !names.Add(column.Name));
        if (duplicate is not null)
            throw new ArgumentException($"Column '{duplicate.Name}' is specified more than once.", nameof(columns));
    }

    public ValueArray<ColumnSchema> Columns { get; }

    public ColumnSchema this[string name] =>
        TryGet(name, out var column)
            ? column
            : throw new KeyNotFoundException($"No column named '{name}' exists.");

    public bool TryGet(string name, [NotNullWhen(true)] out ColumnSchema? column)
    {
        // Every fit looks up its columns, so this avoids the memory that a query needs.
        foreach (var candidate in Columns.AsSpan())
        {
            if (string.Equals(candidate.Name, name, StringComparison.Ordinal))
            {
                column = candidate;
                return true;
            }
        }

        column = null;
        return false;
    }

    /// <summary>Returns the schema of the named columns in the given order.</summary>
    /// <exception cref="KeyNotFoundException">A column does not exist.</exception>
    public DataSchema Select(params IReadOnlyList<string> names) => new([.. names.Select(name => this[name])]);

    /// <summary>Whether <paramref name="data"/> has every column of this schema with the same element type and shape, and no unknown category.</summary>
    public bool Matches(DataFrame data) => Columns.All(column => column.FindMismatch(data) is null);

    /// <summary>Returns one sentence for each column that <paramref name="data"/> lacks or has with another element type, shape or an unknown category.</summary>
    public ValueArray<string> FindMismatches(DataFrame data)
    {
        return [.. Columns.Select(column => column.FindMismatch(data)).OfType<string>()];
    }

    /// <summary>Returns the columns of a matching table in the order of the schema.</summary>
    /// <inheritdoc cref="ColumnSchema.SelectFrom" path="/remarks"/>
    internal Series[] SelectColumns(DataFrame data)
    {
        return [.. Columns.Select(column => column.SelectFrom(data))];
    }

    /// <summary>Throws unless <see cref="Matches"/> accepts <paramref name="data"/>.</summary>
    /// <exception cref="ArgumentException">The message contains every sentence of <see cref="FindMismatches"/>.</exception>
    public void ThrowIfMismatched(DataFrame data, [CallerArgumentExpression(nameof(data))] string? parameterName = null)
    {
        if (!Matches(data))
            throw CreateMismatchException(data, parameterName);
    }

    /// <summary>Creates the exception of <see cref="ThrowIfMismatched"/> for a caller that has found a mismatch itself.</summary>
    internal ArgumentException CreateMismatchException(DataFrame data, string? parameterName) =>
        new(string.Join(" ", FindMismatches(data)), parameterName);
}
