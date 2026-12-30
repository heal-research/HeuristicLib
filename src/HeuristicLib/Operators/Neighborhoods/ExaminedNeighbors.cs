using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>Neighbors whose qualities are known, from scores or from full evaluations.</summary>
/// <remarks>
/// <see cref="Confirm"/> returns a neighbor with its full evaluation and compares that with the score. An algorithm that
/// moves only to confirmed neighbors never publishes a score, and it fails instead of following wrong scores. An
/// algorithm that accepts many neighbors in each iteration takes them with <see cref="Accept"/> and confirms what it
/// publishes.
/// <para>
/// A limit of evaluations keeps one evaluation back from scores, so the first neighbor confirmed after them has one. It is
/// gone for a second neighbor, after a batch without scores was examined in between, or when another thread or a
/// <see cref="Composition.ScoreVerifyingEvaluator{TCandidate}"/> took it.
/// </para>
/// <see cref="NeighborExamination"/> creates it.
/// </remarks>
public sealed class ExaminedNeighbors<TCandidate>
{
    private readonly IEvaluationExecutor<TCandidate> evaluator;
    private readonly EvaluatedCandidate<TCandidate> current;
    private readonly IProblem problem;
    private readonly IRandomNumberGenerator random;

    // The finished neighbors with a full evaluation, or null when the evaluator scored the batch.
    private readonly IReadOnlyList<TCandidate>? built;

    // The last neighbor that was asked for, so that accepting and confirming it builds and evaluates it once. It is one
    // object, so that several threads read an index together with its own neighbor.
    private Known? taken;

    private sealed record Known(int Index, EvaluatedCandidate<TCandidate> Neighbor, bool IsConfirmed);

    internal ExaminedNeighbors(
        IEvaluationExecutor<TCandidate> evaluator, Neighbors<TCandidate> neighbors, EvaluatedCandidate<TCandidate> current,
        IRandomNumberGenerator random, IProblem problem)
    {
        if (!ReferenceEquals(neighbors.Current, current.Candidate)
            && !EqualityComparer<TCandidate>.Default.Equals(neighbors.Current, current.Candidate))
            throw new ArgumentException("The neighbors belong to another solution than the current one.", nameof(neighbors));

        this.evaluator = evaluator;
        this.current = current;
        this.problem = problem;
        this.random = random;
        if (neighbors.Count == 0)
        {
            (Neighbors, Qualities) = (neighbors, []);
            return;
        }

        var qualities = evaluator.TryScore(neighbors, current.ObjectiveVector, random.Fork("Scoring"));
        if (qualities is null)
        {
            built = neighbors.BuildAll();
            qualities = evaluator.EvaluateWithinLimit(built, random.Fork("Evaluator"));
        }

        Qualities = qualities;
        // A limit answers for the first neighbors only.
        Neighbors = neighbors.Take(Qualities.Count);
    }

    /// <summary>The neighbors, without those at the end that a limit of the evaluator leaves no evaluation for.</summary>
    public Neighbors<TCandidate> Neighbors { get; }

    /// <summary>How good each neighbor is, in the order of the batch.</summary>
    /// <remarks>
    /// A score can differ from the full evaluation of the same neighbor by rounding. Compare <see cref="Confirm"/> with a
    /// quality from another step, such as the best one so far, when a difference that small matters.
    /// </remarks>
    public IReadOnlyList<ObjectiveVector> Qualities { get; }

    /// <summary>Whether every neighbor has its full evaluation, because the batch was not scored.</summary>
    internal bool IsEvaluated => built is not null;

    /// <summary>
    /// Returns the neighbor with its full evaluation, which it already has when the batch was not scored, or null when a
    /// limit of the evaluator has no evaluation left for it.
    /// </summary>
    /// <remarks>A search that gets null stays where it is, because it cannot know how good the neighbor really is.</remarks>
    /// <exception cref="InvalidOperationException">The full evaluation contradicts the neighbor's score.</exception>
    public EvaluatedCandidate<TCandidate>? Confirm(int index)
    {
        if (built is not null)
            return built[index].ToEvaluated(Qualities[index]);
        if (taken is Known { IsConfirmed: true } known && known.Index == index)
            return known.Neighbor;

        var accepted = Take(index);
        if (evaluator.EvaluateWithinLimit([accepted.Candidate], random.Fork("Confirmation").Fork(index)) is not [var quality])
            return null;

        MoveScores.ThrowIfContradicted(problem, Neighbors.GetMove(index), current.ObjectiveVector, Qualities[index], quality);
        var confirmed = accepted.Candidate.ToEvaluated(quality);
        taken = new(index, confirmed, IsConfirmed: true);
        return confirmed;
    }

    /// <summary>
    /// Returns the neighbor with its score as its quality, for a search that takes many steps between two full evaluations.
    /// </summary>
    /// <remarks>
    /// The scores of the next step start from this one, so rounding adds up until <see cref="Confirm"/>. A large value that
    /// goes away, such as a penalty, leaves a rounding error behind that would later look like a wrong score. A neighbor
    /// whose quality is much closer to zero than the current one is therefore evaluated in full at once, if a limit has an
    /// evaluation left.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The neighbor was evaluated in full, which contradicts its score.</exception>
    public EvaluatedCandidate<TCandidate> Accept(int index)
    {
        return (built is not null || MoveScores.LosesPrecision(current.ObjectiveVector, Qualities[index]) ? Confirm(index) : null)
            ?? Take(index);
    }

    private EvaluatedCandidate<TCandidate> Take(int index)
    {
        if (taken is Known known && known.Index == index)
            return known.Neighbor;

        var accepted = new Known(index, Neighbors.Build(index).ToEvaluated(Qualities[index]), IsConfirmed: false);
        taken = accepted;
        return accepted.Neighbor;
    }
}

/// <summary>What an algorithm does with neighbors: find out how good they are, and take one step of a descent.</summary>
public static class NeighborExamination
{
    extension<TCandidate>(IEvaluationExecutor<TCandidate> evaluator)
    {
        /// <summary>
        /// Finds out how good the neighbors are, from scores where the evaluator has them and by building and evaluating them
        /// otherwise.
        /// </summary>
        /// <param name="neighbors">The neighbors of <paramref name="current"/>.</param>
        /// <param name="current">The current solution with the quality this evaluator gave it.</param>
        /// <param name="random">The random number generator for all calls to the evaluator.</param>
        /// <param name="problem">The problem of the run, which an error message names.</param>
        public ExaminedNeighbors<TCandidate> Examine(
            Neighbors<TCandidate> neighbors, EvaluatedCandidate<TCandidate> current, IRandomNumberGenerator random, IProblem problem)
        {
            return new(evaluator, neighbors, current, random, problem);
        }
    }
}
