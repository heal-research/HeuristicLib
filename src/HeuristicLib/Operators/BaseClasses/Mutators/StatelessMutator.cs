using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

public abstract record StatelessMutator<TCandidate, TSearchSpace, TProblem> : Mutator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected sealed override IMutationExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TRunSearchState> scope) => CreateExecutor(scope.Problem, scope.CancellationToken);

    // Lets the single-candidate base check the token between candidates, and the move base draw moves.
    private protected virtual IMutationExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem);

    public abstract IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    private sealed class Executor(StatelessMutator<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => configuration.Mutate(parents, random, problem.SearchSpace, problem);
    }
}

public abstract record StatelessMutator<TCandidate, TSearchSpace> : Mutator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    protected sealed override IMutationExecutor<TCandidate> CreateExecutor<TRunSearchState>(
        ResolutionScope<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TRunSearchState> scope)
    {
        return CreateExecutor(scope.Problem, scope.CancellationToken);
    }

    // Lets the single-candidate base check the token between candidates, and the move base draw moves.
    private protected virtual IMutationExecutor<TCandidate> CreateExecutor(
        IProblem<TCandidate, TSearchSpace> problem, CancellationToken cancellationToken)
    {
        return new Executor(this, problem.SearchSpace);
    }

    public abstract IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace);

    private sealed class Executor(StatelessMutator<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => configuration.Mutate(parents, random, searchSpace);
    }
}

public abstract record StatelessMutator<TCandidate> : Mutator<TCandidate>, IMutationExecutor<TCandidate>
{
    protected sealed override IMutationExecutor<TCandidate> CreateExecutor<TRunSearchState>(
        ResolutionScope<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>, TRunSearchState> scope)
    {
        return CreateExecutor(scope.Problem, scope.CancellationToken);
    }

    // Lets the single-candidate base check the token between candidates, and the move base draw moves.
    private protected virtual IMutationExecutor<TCandidate> CreateExecutor(
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CancellationToken cancellationToken)
    {
        return this;
    }

    public abstract IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random);
}
