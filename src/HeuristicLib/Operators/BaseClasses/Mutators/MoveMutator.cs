using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

/// <summary>A mutator whose random change is a move, which it can therefore draw without building the mutant.</summary>
/// <remarks>
/// <see cref="TryDrawMove"/> is all that mutating needs. A search that draws neighbors, such as simulated annealing, gets
/// the moves, and a problem with <see cref="IScoresMoves{TCandidate,TMove}"/> scores them. When a complete search over the
/// moves is sensible, a <see cref="MoveNeighborhood{TCandidate,TMove}"/> lists them.
/// </remarks>
public abstract record MoveMutator<TCandidate, TSearchSpace, TProblem, TMove> : SingleCandidateMutator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TMove : IMove<TCandidate>
{
    /// <summary>
    /// Whether the configured settings change a candidate by one move. Where they do not, as when several positions
    /// change at once, <see cref="MutateWithoutMove"/> mutates, and the mutants are evaluated in full.
    /// </summary>
    protected virtual bool UsesMoves => true;

    /// <summary>Draws one move. Returns false when the candidate has none, which leaves it unchanged.</summary>
    public abstract bool TryDrawMove(
        TCandidate current, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem, out TMove move);

    /// <summary>Mutates when <see cref="UsesMoves"/> is false.</summary>
    protected virtual TCandidate MutateWithoutMove(
        TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem)
    {
        throw new NotSupportedException($"{GetType().Name} says that it uses no moves, so it must override {nameof(MutateWithoutMove)}.");
    }

    // Sealed so that a derived mutator cannot change what mutating returns without changing the move that a search draws.
    public sealed override TCandidate MutateCandidate(
        TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem)
    {
        if (!UsesMoves)
            return MutateWithoutMove(parent, random, searchSpace, problem);
        return TryDrawMove(parent, random, searchSpace, problem, out var move) ? move.Apply(parent) : parent;
    }

    private protected sealed override IMutationExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken)
    {
        return UsesMoves ? new Executor(this, problem, cancellationToken) : base.CreateExecutor(problem, cancellationToken);
    }

    private sealed class Executor(
        MoveMutator<TCandidate, TSearchSpace, TProblem, TMove> configuration, TProblem problem, CancellationToken cancellationToken)
        : MoveMutationExecutor<TCandidate, TMove>(cancellationToken)
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            return configuration.MutateAll(parents, random, problem.SearchSpace, problem, CancellationToken);
        }
        protected override bool TryDrawMove(TCandidate current, IRandomNumberGenerator random, out TMove move)
        {
            return configuration.TryDrawMove(current, random, problem.SearchSpace, problem, out move);
        }
    }
}

/// <inheritdoc cref="MoveMutator{TCandidate,TSearchSpace,TProblem,TMove}"/>
public abstract record MoveMutator<TCandidate, TSearchSpace, TMove> : SingleCandidateMutator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TMove : IMove<TCandidate>
{
    /// <summary>
    /// Whether the configured settings change a candidate by one move. Where they do not, as when several positions
    /// change at once, <see cref="MutateWithoutMove"/> mutates, and the mutants are evaluated in full.
    /// </summary>
    protected virtual bool UsesMoves => true;

    /// <summary>Draws one move. Returns false when the candidate has none, which leaves it unchanged.</summary>
    public abstract bool TryDrawMove(TCandidate current, IRandomNumberGenerator random, TSearchSpace searchSpace, out TMove move);

    /// <summary>Mutates when <see cref="UsesMoves"/> is false.</summary>
    protected virtual TCandidate MutateWithoutMove(TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace)
    {
        throw new NotSupportedException($"{GetType().Name} says that it uses no moves, so it must override {nameof(MutateWithoutMove)}.");
    }

    // Sealed so that a derived mutator cannot change what mutating returns without changing the move that a search draws.
    public sealed override TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace)
    {
        if (!UsesMoves)
            return MutateWithoutMove(parent, random, searchSpace);
        return TryDrawMove(parent, random, searchSpace, out var move) ? move.Apply(parent) : parent;
    }

    private protected sealed override IMutationExecutor<TCandidate> CreateExecutor(
        IProblem<TCandidate, TSearchSpace> problem, CancellationToken cancellationToken)
    {
        return UsesMoves ? new Executor(this, problem.SearchSpace, cancellationToken) : base.CreateExecutor(problem, cancellationToken);
    }

    private sealed class Executor(
        MoveMutator<TCandidate, TSearchSpace, TMove> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken)
        : MoveMutationExecutor<TCandidate, TMove>(cancellationToken)
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            return configuration.MutateAll(parents, random, searchSpace, CancellationToken);
        }
        protected override bool TryDrawMove(TCandidate current, IRandomNumberGenerator random, out TMove move)
        {
            return configuration.TryDrawMove(current, random, searchSpace, out move);
        }
    }
}

/// <inheritdoc cref="MoveMutator{TCandidate,TSearchSpace,TProblem,TMove}"/>
public abstract record MoveMutator<TCandidate, TMove> : SingleCandidateMutator<TCandidate>
    where TMove : IMove<TCandidate>
{
    /// <summary>
    /// Whether the configured settings change a candidate by one move. Where they do not, as when several positions
    /// change at once, <see cref="MutateWithoutMove"/> mutates, and the mutants are evaluated in full.
    /// </summary>
    protected virtual bool UsesMoves => true;

    /// <summary>Draws one move. Returns false when the candidate has none, which leaves it unchanged.</summary>
    public abstract bool TryDrawMove(TCandidate current, IRandomNumberGenerator random, out TMove move);

    /// <summary>Mutates when <see cref="UsesMoves"/> is false.</summary>
    protected virtual TCandidate MutateWithoutMove(TCandidate parent, IRandomNumberGenerator random)
    {
        throw new NotSupportedException($"{GetType().Name} says that it uses no moves, so it must override {nameof(MutateWithoutMove)}.");
    }

    // Sealed so that a derived mutator cannot change what mutating returns without changing the move that a search draws.
    public sealed override TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random)
    {
        if (!UsesMoves)
            return MutateWithoutMove(parent, random);
        return TryDrawMove(parent, random, out var move) ? move.Apply(parent) : parent;
    }

    private protected sealed override IMutationExecutor<TCandidate> CreateExecutor(
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CancellationToken cancellationToken)
    {
        return UsesMoves ? new Executor(this, cancellationToken) : base.CreateExecutor(problem, cancellationToken);
    }

    private sealed class Executor(MoveMutator<TCandidate, TMove> configuration, CancellationToken cancellationToken)
        : MoveMutationExecutor<TCandidate, TMove>(cancellationToken)
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            return configuration.MutateAll(parents, random, CancellationToken);
        }
        protected override bool TryDrawMove(TCandidate current, IRandomNumberGenerator random, out TMove move)
        {
            return configuration.TryDrawMove(current, random, out move);
        }
    }
}
