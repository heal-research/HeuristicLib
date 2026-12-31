using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>
/// Why an operator cannot be used over a search space.
/// </summary>
public enum IncompatibilityReason
{
    /// <summary>The operator does not guarantee an invariant the space requires of its members.</summary>
    OutputMayLeaveTheSearchSpace,

    /// <summary>The operator requires an input invariant the space does not guarantee of its members.</summary>
    InputMayNotBeAccepted
}

/// <summary>
/// One reason an operator and a search space are incompatible, naming the invariant that decided it.
/// </summary>
public sealed record Incompatibility(IncompatibilityReason Reason, string InvariantName, string Explanation)
{
    public override string ToString() => Explanation;
}

/// <summary>
/// Decides whether an operator may be used over a search space, from the invariants both declare.
/// </summary>
/// <remarks>
/// Two checks, because an operator can fail either one alone: whether everything the space requires of its members is
/// guaranteed by the operator, and whether everything the operator requires of its input is guaranteed by the space.
/// </remarks>
public static class SearchSpaceCompatibility
{
    /// <summary>
    /// Reports every reason <paramref name="candidateOperator"/> cannot be used over <paramref name="searchSpace"/>,
    /// or an empty list when it can.
    /// </summary>
    /// <remarks>
    /// Checking is per invariant, and declaring is opt in: an operator that declares no contract, or answers
    /// <see langword="null"/> for an invariant, is not checked for it.
    /// </remarks>
    public static IReadOnlyList<Incompatibility> Check<TCandidate>(IOperator candidateOperator, ISearchSpace<TCandidate> searchSpace) =>
        Check(candidateOperator, searchSpace, restoredLater: [], missing: []);

    internal static IReadOnlyList<Incompatibility> Check<TCandidate>(IOperator candidateOperator, ISearchSpace<TCandidate> searchSpace,
        ImmutableHashSet<ICandidateInvariant<TCandidate>> restoredLater, ImmutableHashSet<ICandidateInvariant<TCandidate>> missing)
    {
        if (candidateOperator is not IOperatorContract<TCandidate> contract)
        {
            return [];
        }

        var spaceInvariants = searchSpace.Invariants;
        var required = contract.Requires;
        var operatorName = ExecutionSignature.Name(candidateOperator.GetType());
        var searchSpaceName = ExecutionSignature.Name(searchSpace.GetType());
        var incompatibilities = new List<Incompatibility>();

        incompatibilities.AddRange(spaceInvariants
            .Where(invariant => contract.Ensures(invariant) == false && !restoredLater.Contains(invariant))
            .Select(invariant => new Incompatibility(
                IncompatibilityReason.OutputMayLeaveTheSearchSpace,
                invariant.Name,
                $"{operatorName} does not ensure {invariant.Name}, which {searchSpaceName} requires of its members, so its output may leave the search space.")));

        incompatibilities.AddRange(required
            .Where(invariant => !IsEntailedByAny([.. spaceInvariants.Except(missing)], invariant))
            .Select(invariant => new Incompatibility(
                IncompatibilityReason.InputMayNotBeAccepted,
                invariant.Name,
                $"{operatorName} requires {invariant.Name} of its input, which {searchSpaceName} does not guarantee of its members, so the operator may be handed a candidate it cannot accept.")));

        return incompatibilities;
    }

    /// <summary>
    /// Determines whether <paramref name="candidateOperator"/> may be used over <paramref name="searchSpace"/>.
    /// </summary>
    public static bool IsCompatible<TCandidate>(IOperator candidateOperator, ISearchSpace<TCandidate> searchSpace) =>
        Check(candidateOperator, searchSpace).Count == 0;

    private static bool IsEntailedByAny<TCandidate>(IReadOnlyList<ICandidateInvariant<TCandidate>> available, ICandidateInvariant<TCandidate> needed)
    {
        return available.Any(invariant => invariant.Implies(needed));
    }
}
