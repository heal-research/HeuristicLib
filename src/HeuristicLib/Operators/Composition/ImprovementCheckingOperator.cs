using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Adds objective-aware retention to a mutator or refiner. It evaluates each candidate before and after the change and
/// keeps whichever one the configured criterion preferred.
/// </summary>
/// <remarks>
/// <para>
/// The algorithm still evaluates the returned candidate afterwards, so a naive configuration performs three problem
/// evaluations per changed candidate: two here and one in the algorithm. Sharing one
/// <see cref="CachingEvaluator{TCandidate}"/> instance with the algorithm turns the third into a
/// cache hit.
/// </para>
/// <para>
/// A child that cannot improve a candidate returns it unchanged, so the candidate stays the same whatever the criterion
/// decides. A failed change is therefore never turned into a worse candidate. Both comparison evaluations draw from
/// their own random stream, so a noisy problem measures the two candidates with independent noise.
/// </para>
/// <para>
/// Wrapping order matters and expresses genuinely different searches. An
/// <see cref="IteratedOperator{TOperation, TCandidate}"/> around this operator is a hill climb that
/// keeps each round only if it improved, while this operator around an iterated one runs every round and then accepts or
/// rejects the final result once.
/// </para>
/// </remarks>
[Configuration("ImprovementCheckingOperator")]
public sealed record ImprovementCheckingOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>
    where TOperation : ICandidateInputOperation<TOperation>, ICandidateOperation<TOperation>
{
    public ImprovementCheckingOperator(IOperator<TOperation, TCandidate> childOperator) : base(childOperator)
    {
    }

    /// <summary>
    /// Gets the evaluator used for both comparison evaluations.
    /// </summary>
    /// <remarks>
    /// The default is an unwrapped <see cref="ProblemEvaluator{TCandidate,TSearchSpace,TProblem}"/> and is therefore
    /// invisible to budgets and analysis. Supply the same evaluator configuration the algorithm uses to have these
    /// evaluations counted, limited or served from one shared cache.
    /// </remarks>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

    /// <summary>
    /// Gets the criterion deciding whether a changed candidate is kept.
    /// </summary>
    /// <remarks>
    /// The default is <see cref="ImprovementChecking.Default"/>, which requires a strictly better objective vector where
    /// the problem defines a total objective order and dominance where it does not. Supplying a criterion lets
    /// acceptance be driven by one dimension of a multi-objective problem, or by a threshold, while selection continues
    /// to use the full objective vector.
    /// </remarks>
    public IImprovementCriterion Criterion { get; init; } = ImprovementChecking.Default;

    public static Parameter<ImprovementCheckingOperator<TOperation, TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static owner => owner.Evaluator, static (owner, value) => owner with { Evaluator = value });

    public static Parameter<ImprovementCheckingOperator<TOperation, TCandidate>, IImprovementCriterion> CriterionParameter { get; } =
        new(nameof(Criterion), static owner => owner.Criterion, static (owner, value) => owner with { Criterion = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [EvaluatorParameter, CriterionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    // It can keep the original candidate, so it restores nothing.
    public override bool Restores(ICandidateInvariant<TCandidate> invariant) => false;

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.WrapCandidates<TCandidate, TSearchState>(scope.ResolveOperator(ChildOperator),
            new ImprovementWrapper(scope.Resolve(Evaluator), Criterion, scope.Problem));

    private sealed class ImprovementWrapper(IEvaluationExecutor<TCandidate> evaluator, IImprovementCriterion criterion, IProblem problem)
        : ICandidateInvocationWrapper<TCandidate>
    {
        public IReadOnlyList<TResult> Invoke<TExecutor, TResult>(TExecutor executor, IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random,
            Func<TExecutor, IReadOnlyList<TCandidate>, IRandomNumberGenerator, IReadOnlyList<TResult>> call)
            where TExecutor : class, IExecutor
        {
            // The result of a candidate operation is a list of candidates, so TResult is TCandidate.
            if (candidates.Count == 0)
                return (IReadOnlyList<TResult>)candidates;

            var evaluationRandom = random.Fork(nameof(Evaluator));
            var originalObjectiveVectors = evaluator.Evaluate(candidates, evaluationRandom.Fork(0));
            var changed = (IReadOnlyList<TCandidate>)call(executor, candidates, random.Fork(nameof(ChildOperator)));
            if (changed.Count != candidates.Count)
                throw new InvalidOperationException($"The operator returned {changed.Count} candidates for {candidates.Count} candidates. Checking for improvement needs exactly one candidate for each candidate.");

            var changedObjectiveVectors = evaluator.Evaluate(changed, evaluationRandom.Fork(1));

            var accepted = new TCandidate[candidates.Count];
            for (var index = 0; index < accepted.Length; index++)
            {
                accepted[index] = criterion.IsImprovement(changedObjectiveVectors[index], originalObjectiveVectors[index], problem.Objective)
                    ? changed[index]
                    : candidates[index];
            }

            return (IReadOnlyList<TResult>)(object)accepted;
        }
    }
}

public static class ImprovementCheckingOperator
{
    public static ImprovementCheckingOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator)
        where TOperation : ICandidateInputOperation<TOperation>, ICandidateOperation<TOperation> => new(childOperator);

    public static ImprovementCheckingOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, IImprovementCriterion criterion)
        where TOperation : ICandidateInputOperation<TOperation>, ICandidateOperation<TOperation> => new(childOperator) { Criterion = criterion };

    public static ImprovementCheckingOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, IOperator<Evaluation, TCandidate> evaluator)
        where TOperation : ICandidateInputOperation<TOperation>, ICandidateOperation<TOperation> => new(childOperator) { Evaluator = evaluator };

    public static ImprovementCheckingOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, IOperator<Evaluation, TCandidate> evaluator, IImprovementCriterion criterion)
        where TOperation : ICandidateInputOperation<TOperation>, ICandidateOperation<TOperation> => new(childOperator) { Evaluator = evaluator, Criterion = criterion };
}

/// <summary>
/// Decides whether a refined objective vector counts as an improvement over the objective vector it came from.
/// </summary>
/// <remarks>
/// The two operands are not interchangeable: the criterion answers one directed question rather than defining an
/// ordering, and it receives the objective directions a comparer would not.
/// </remarks>
public interface IImprovementCriterion : IConfigurationNode
{
    /// <summary>
    /// Decides whether <paramref name="refined"/> is an improvement over <paramref name="original"/>.
    /// </summary>
    /// <param name="refined">The objective vector measured for the refined candidate.</param>
    /// <param name="original">The objective vector measured for the candidate before refinement.</param>
    /// <param name="objectiveDirections">The problem's objective directions and total objective order.</param>
    bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections);
}

public static class ImprovementChecking
{
    /// <inheritdoc cref="DefaultImprovementCriterion"/>
    public static DefaultImprovementCriterion Default { get; } = new();

    /// <inheritdoc cref="StrictlyBetterCriterion"/>
    public static StrictlyBetterCriterion StrictlyBetter { get; } = new();

    /// <inheritdoc cref="NotWorseCriterion"/>
    public static NotWorseCriterion NotWorse { get; } = new();

    /// <inheritdoc cref="DominanceCriterion"/>
    public static DominanceCriterion Dominance { get; } = new();

    /// <inheritdoc cref="MinimumImprovementCriterion"/>
    public static MinimumImprovementCriterion MinimumImprovement(double delta) => new(delta);

    /// <inheritdoc cref="MinimumRelativeImprovementCriterion"/>
    public static MinimumRelativeImprovementCriterion MinimumRelativeImprovement(double fraction) => new(fraction);
}

/// <summary>
/// Requires a strictly better objective vector where the problem defines a total objective order, and dominance where
/// it does not.
/// </summary>
/// <remarks>
/// Single-objective problems and multi-objective problems configured with a weighted-sum or lexicographic order all
/// define a total order, so a deliberately configured order decides the comparison. An ordinary Pareto multi-objective
/// problem has no total order and falls back to dominance. <see cref="StrictlyBetterCriterion"/> applies the same rule.
/// </remarks>
[Configuration("DefaultImprovementCriterion")]
public sealed record DefaultImprovementCriterion : IImprovementCriterion
{
    public bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections)
    {
        return refined.IsBetterThan(original, objectiveDirections);
    }
}

/// <summary>
/// Requires a strictly better objective vector, so an equally good refinement is not an improvement.
/// </summary>
/// <remarks>
/// The problem's total objective order decides. Where the problem defines none, the refinement must dominate the
/// original, so one that trades one objective for another is rejected.
/// </remarks>
[Configuration("StrictlyBetterCriterion")]
public sealed record StrictlyBetterCriterion : IImprovementCriterion
{
    public bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections)
    {
        return refined.IsBetterThan(original, objectiveDirections);
    }
}

/// <summary>
/// Requires an objective vector that is better or equally good, so an equally good refinement is an improvement.
/// </summary>
/// <remarks>
/// The problem's total objective order decides. Where the problem defines none, the refinement must dominate the
/// original or equal it on every objective. A refinement that trades one objective for another is rejected although the
/// original does not dominate it, because a sequence of such trades can end in a candidate that the first one dominates.
/// </remarks>
[Configuration("NotWorseCriterion")]
public sealed record NotWorseCriterion : IImprovementCriterion
{
    public bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections)
    {
        return objectiveDirections.HasTotalOrder
            ? objectiveDirections.TotalOrderComparer.Compare(refined, original) <= 0
            : refined.CompareTo(original, objectiveDirections) is DominanceRelation.Dominates or DominanceRelation.Equal;
    }
}

/// <summary>
/// Requires the refined objective vector to dominate the original one, so it must be at least as good on every
/// objective and better on at least one. Applies to any number of objectives and needs no total objective order.
/// </summary>
[Configuration("DominanceCriterion")]
public sealed record DominanceCriterion : IImprovementCriterion
{
    public bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections) =>
        refined.Dominates(original, objectiveDirections);
}

/// <summary>
/// Requires every objective to improve by at least <see cref="Delta"/> in that objective's own direction.
/// </summary>
/// <param name="Delta">
/// The improvement every objective has to reach. The expected value is finite and nonnegative. Zero accepts any candidate
/// that is not worse, and a negative value tolerates a worsening.
/// </param>
/// <remarks>
/// <para>
/// The margin is direction-correct: for a minimized objective it is <c>original - refined</c>, and for a maximized one
/// it is <c>refined - original</c>. A positive <see cref="Delta"/> therefore always means "better by at least this
/// much", regardless of direction.
/// </para>
/// <para>
/// <see cref="Delta"/> is retained exactly as configured and is never clamped. Zero accepts any refinement that is not
/// worse on any objective, and a negative value deliberately tolerates a bounded worsening. A <see cref="double.NaN"/>
/// value accepts nothing. A NaN margin, which arises when either objective value is NaN or both are the same infinity,
/// is never an improvement.
/// </para>
/// <para>
/// Every objective must clear the margin, which is a strict requirement for a multi-objective problem. Prefer
/// <see cref="DominanceCriterion"/> when the objectives are meant to trade off against one another.
/// </para>
/// </remarks>
[Configuration("MinimumImprovementCriterion")]
public sealed record MinimumImprovementCriterion(double Delta) : IImprovementCriterion
{
    public static Parameter<MinimumImprovementCriterion, double> DeltaParameter { get; } =
        new(nameof(Delta), static criterion => criterion.Delta, static (criterion, value) => criterion with { Delta = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [DeltaParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections)
    {
        ImprovementMargin.EnsureConsistent(refined, original, objectiveDirections);

        for (var index = 0; index < refined.Count; index++)
        {
            // The negation is required, not stylistic. A NaN margin arises whenever either objective value is NaN, and
            // `!(margin >= Delta)` rejects it while `margin < Delta` would accept it, because every comparison against
            // NaN is false. Rewriting this to the opposite operator would silently make a NaN objective an improvement.
#pragma warning disable S1940 // negated comparison is what rejects a NaN margin
            if (!(ImprovementMargin.Signed(refined[index], original[index], objectiveDirections.Directions[index]) >= Delta))
#pragma warning restore S1940
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// Requires every objective to improve by at least <see cref="Fraction"/> of the magnitude of its original value, in
/// that objective's own direction.
/// </summary>
/// <param name="Fraction">
/// The improvement every objective has to reach, as a fraction of its original value, so <c>0.01</c> requires one
/// percent. The expected value is finite and nonnegative.
/// </param>
/// <remarks>
/// <para>
/// The required margin for each objective is <c>|original| * Fraction</c>, so the criterion is scale free and
/// direction-correct in the same way as <see cref="MinimumImprovementCriterion"/>.
/// </para>
/// <para>
/// <see cref="Fraction"/> is retained exactly as configured and is never clamped. Where an original value or the
/// fraction is zero the required margin is zero, so any refinement that is not worse on that objective clears it. A
/// step from an infinite value to a finite better one is an infinite improvement and clears any finite fraction. A
/// negative fraction tolerates a worsening in proportion to the original value, and <see cref="double.NaN"/> accepts
/// nothing. A NaN margin, which arises when either objective value is <see cref="double.NaN"/> or both are the same
/// infinity, is never an improvement.
/// </para>
/// </remarks>
[Configuration("MinimumRelativeImprovementCriterion")]
public sealed record MinimumRelativeImprovementCriterion(double Fraction) : IImprovementCriterion
{
    public static Parameter<MinimumRelativeImprovementCriterion, double> FractionParameter { get; } =
        new(nameof(Fraction), static criterion => criterion.Fraction, static (criterion, value) => criterion with { Fraction = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [FractionParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections)
    {
        ImprovementMargin.EnsureConsistent(refined, original, objectiveDirections);

        for (var index = 0; index < refined.Count; index++)
        {
            // Avoid 0 * Infinity producing NaN while still letting a NaN fraction or NaN objective fail the check.
            var required = !double.IsNaN(Fraction) && (Fraction == 0.0 || original[index] == 0.0)
                ? 0.0
                : Math.Abs(original[index]) * Fraction;

            // As in MinimumImprovementCriterion, the negation is what rejects a NaN margin. See the note there before
            // rewriting this to the opposite operator.
#pragma warning disable S1940 // negated comparison is what rejects a NaN margin
            if (!(ImprovementMargin.Signed(refined[index], original[index], objectiveDirections.Directions[index]) >= required))
#pragma warning restore S1940
            {
                return false;
            }
        }

        return true;
    }
}

internal static class ImprovementMargin
{
    /// <summary>
    /// Returns how much better <paramref name="refined"/> is than <paramref name="original"/> for one objective, so a
    /// positive result always means better regardless of the objective's direction.
    /// </summary>
    internal static double Signed(double refined, double original, ObjectiveDirection direction) => direction switch
    {
        ObjectiveDirection.Minimize => original - refined,
        ObjectiveDirection.Maximize => refined - original,
        _ => throw new InvalidOperationException($"Unsupported objective direction: {direction}.")
    };

    internal static void EnsureConsistent(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections)
    {
        if (refined.Count != original.Count)
            throw new ArgumentException("Objective values must have the same length");

        if (refined.Count != objectiveDirections.Directions.Length)
            throw new ArgumentException("An objective vector must have one value for each direction of the problem's objective.");
    }
}

public static class ImprovementCheckingOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : ICandidateInputOperation<TOperation>, ICandidateOperation<TOperation>
    {
        /// <summary>Keeps each changed candidate only if it improves the original one.</summary>
        public ImprovementCheckingOperator<TOperation, TCandidate> CheckedForImprovement() => ImprovementCheckingOperator.Create(source);

        /// <summary>Keeps each changed candidate only if it improves the original one.</summary>
        public ImprovementCheckingOperator<TOperation, TCandidate> CheckedForImprovement(IImprovementCriterion criterion) => ImprovementCheckingOperator.Create(source, criterion);

        /// <summary>Keeps each changed candidate only if it improves the original one.</summary>
        public ImprovementCheckingOperator<TOperation, TCandidate> CheckedForImprovement(IOperator<Evaluation, TCandidate> evaluator) => ImprovementCheckingOperator.Create(source, evaluator);

        /// <summary>Keeps each changed candidate only if it improves the original one.</summary>
        public ImprovementCheckingOperator<TOperation, TCandidate> CheckedForImprovement(IOperator<Evaluation, TCandidate> evaluator, IImprovementCriterion criterion) => ImprovementCheckingOperator.Create(source, evaluator, criterion);
    }
}
