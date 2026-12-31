namespace HEAL.HeuristicLib.Execution;

/// <summary>
/// A search space together with its candidate type, so a walk over a configuration can check operators against it
/// where it does not know the candidate type statically.
/// </summary>
/// <remarks>
/// A parameter whose children run over a search space their owner derives returns one from
/// <see cref="Parameter{TOwner, TValue}.ChildSearchSpace"/>. Create it with <see cref="Of{TCandidate}"/>.
/// </remarks>
public abstract class TypedSearchSpace
{
    private protected TypedSearchSpace()
    {
    }

    public abstract ISearchSpace SearchSpace { get; }

    /// <summary>Returns <paramref name="searchSpace"/> together with its candidate type.</summary>
    public static TypedSearchSpace Of<TCandidate>(ISearchSpace<TCandidate> searchSpace)
    {
        return new Typed<TCandidate>(searchSpace, [], []);
    }

    /// <summary>
    /// Reports every reason <paramref name="candidateOperator"/> cannot be used over the search space, or an empty list
    /// when it can or when it is an operator over another candidate type.
    /// </summary>
    public abstract IReadOnlyList<Incompatibility> Check(IOperator candidateOperator);

    // The same search space as seen by one stage of a sequence: what earlier stages broke and what later stages restore.
    internal abstract TypedSearchSpace AtStage(IReadOnlyList<IOperator> stages, int index);

    // Equal for equal search spaces seen from an equal place in a sequence.
    internal abstract object Key { get; }

    public override string ToString() => SearchSpace.ToString() ?? SearchSpace.GetType().Name;

    private sealed class Typed<TCandidate>(ISearchSpace<TCandidate> searchSpace,
        ImmutableHashSet<ICandidateInvariant<TCandidate>> restoredLater, ImmutableHashSet<ICandidateInvariant<TCandidate>> missing) : TypedSearchSpace
    {
        public override ISearchSpace SearchSpace => searchSpace;

        public override IReadOnlyList<Incompatibility> Check(IOperator candidateOperator)
        {
            return SearchSpaceCompatibility.Check(candidateOperator, searchSpace, restoredLater, missing);
        }

        internal override TypedSearchSpace AtStage(IReadOnlyList<IOperator> stages, int index)
        {
            var before = stages.Take(index).OfType<IOperatorContract<TCandidate>>();
            var after = stages.Skip(index + 1).OfType<IOperatorContract<TCandidate>>();
            return new Typed<TCandidate>(searchSpace,
                [.. searchSpace.Invariants.Where(invariant => restoredLater.Contains(invariant) || after.Any(stage => stage.Restores(invariant)))],
                [.. searchSpace.Invariants.Where(invariant => before.Aggregate(missing.Contains(invariant),
                    (isMissing, stage) => !stage.Restores(invariant) && (isMissing || stage.Ensures(invariant) == false)))]);
        }

        internal override object Key => (searchSpace, Positions(restoredLater), Positions(missing));

        private string Positions(ImmutableHashSet<ICandidateInvariant<TCandidate>> invariants) =>
            invariants.IsEmpty ? "" : string.Concat(searchSpace.Invariants.Select(invariant => invariants.Contains(invariant) ? '1' : '0'));
    }
}
