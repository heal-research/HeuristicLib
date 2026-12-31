namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Derives the invariant contract of an operator that delegates to other operators, from the contracts of those
/// children.
/// </summary>
/// <remarks>
/// The rule is conservative in both directions, because any child may run and a composition cannot promise more than
/// its weakest part. An invariant survives the composition only when no child breaks it, and the composition requires
/// whatever any child requires. A composition whose children all run in order uses the rules for a sequence instead,
/// where a later child can restore what an earlier one broke.
/// <para>
/// A composition that changes candidates itself, rather than only delegating, must answer for itself instead of using
/// this.
/// </para>
/// </remarks>
public static class OperatorContractComposition
{
    /// <summary>
    /// Answers for a composition from the answers of <paramref name="children"/>: <see langword="false"/> if any child
    /// breaks the invariant, <see langword="null"/> if none breaks it but any child has no opinion, and
    /// <see langword="true"/> when every child ensures it.
    /// </summary>
    public static bool? Ensures<TCandidate>(IEnumerable<IOperator> children, ICandidateInvariant<TCandidate> invariant)
    {
        var anyUnanswered = false;
        var anyChild = false;

        foreach (var child in children)
        {
            anyChild = true;
            var answer = (child as IOperatorContract<TCandidate>)?.Ensures(invariant);
            if (answer == false)
            {
                return false;
            }

            anyUnanswered |= answer is null;
        }

        return anyChild && !anyUnanswered ? true : null;
    }

    /// <summary>
    /// Determines whether a composition in which any of <paramref name="children"/> may run restores
    /// <paramref name="invariant"/>, which needs every child to restore it.
    /// </summary>
    public static bool Restores<TCandidate>(IReadOnlyList<IOperator> children, ICandidateInvariant<TCandidate> invariant) =>
        children.Count > 0 && children.All(child => child is IOperatorContract<TCandidate> contract && contract.Restores(invariant));

    /// <summary>
    /// Answers for <paramref name="stages"/> that run one after another. A stage that restores the invariant makes up for
    /// every stage before it.
    /// </summary>
    public static bool? EnsuresInSequence<TCandidate>(IReadOnlyList<IOperator> stages, ICandidateInvariant<TCandidate> invariant)
    {
        List<bool?> answers = [.. stages.Select(stage => (stage as IOperatorContract<TCandidate>)?.Ensures(invariant))];
        var lastOpen = answers.FindLastIndex(static answer => answer != true);
        if (lastOpen < 0)
            return stages.Count > 0 ? true : null;
        // Only an invariant that some stage does not ensure needs the answers about restoring it.
        if (IsRestoredAfter(lastOpen))
            return true;

        var lastBroken = answers.FindLastIndex(static answer => answer == false);
        return lastBroken < 0 || IsRestoredAfter(lastBroken) ? null : false;

        bool IsRestoredAfter(int index) => stages.Skip(index + 1).Any(stage => Restores([stage], invariant));
    }

    /// <summary>
    /// Determines whether <paramref name="stages"/> that run one after another restore <paramref name="invariant"/>, which
    /// needs one stage to restore it and every later stage to ensure it.
    /// </summary>
    public static bool RestoresInSequence<TCandidate>(IReadOnlyList<IOperator> stages, ICandidateInvariant<TCandidate> invariant)
    {
        for (var i = stages.Count - 1; i >= 0; i--)
        {
            if (Restores([stages[i]], invariant))
                return true;
            if (i > 0 && (stages[i] as IOperatorContract<TCandidate>)?.Ensures(invariant) != true)
                return false;
        }

        return false;
    }

    /// <summary>
    /// Collects the input requirements of <paramref name="children"/>, without duplicates. Any child may be handed the
    /// composition's input, so the composition requires everything they do.
    /// </summary>
    public static ValueArray<ICandidateInvariant<TCandidate>> Requires<TCandidate>(IEnumerable<IOperator> children)
    {
        return children.OfType<IOperatorContract<TCandidate>>()
            .SelectMany(static child => child.Requires)
            .Distinct()
            .ToValueArray();
    }

    /// <summary>
    /// Collects the input requirements of <paramref name="stages"/> that run one after another, which are those of the
    /// first stage.
    /// </summary>
    /// <remarks>
    /// A later stage receives what the stages before it leave, not the input of the composition. Validation checks its
    /// requirements at its own place, which it learns from <see cref="ISequentialOperator.Stages"/>.
    /// </remarks>
    public static ValueArray<ICandidateInvariant<TCandidate>> RequiresInSequence<TCandidate>(IReadOnlyList<IOperator> stages) =>
        Requires<TCandidate>(stages.Take(1));
}
