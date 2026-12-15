using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators.Refiners;

public abstract record StatelessRefiner<TCandidate, TSearchSpace, TProblem> : Refiner<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected sealed override IRefinementExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TRunSearchState> scope) => CreateExecutor(scope.Problem, scope.CancellationToken);

    // Lets the single-candidate base check the token between candidates.
    private protected virtual IRefinementExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem);

    public abstract IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    private sealed class Executor(StatelessRefiner<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem) : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Refine(candidates, random, problem.SearchSpace, problem);
    }
}

public abstract record StatelessRefiner<TCandidate, TSearchSpace> : Refiner<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    protected sealed override IRefinementExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TRunSearchState> scope) => CreateExecutor(scope.SearchSpace, scope.CancellationToken);

    // Lets the single-candidate base check the token between candidates.
    private protected virtual IRefinementExecutor<TCandidate> CreateExecutor(TSearchSpace searchSpace, CancellationToken cancellationToken) => new Executor(this, searchSpace);

    public abstract IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace);

    private sealed class Executor(StatelessRefiner<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace) : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Refine(candidates, random, searchSpace);
    }
}

public abstract record StatelessRefiner<TCandidate> : Refiner<TCandidate>, IRefinementExecutor<TCandidate>
{
    protected sealed override IRefinementExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>, TRunSearchState> scope) => CreateExecutor(scope.CancellationToken);

    // Lets the single-candidate base check the token between candidates.
    private protected virtual IRefinementExecutor<TCandidate> CreateExecutor(CancellationToken cancellationToken) => this;

    public abstract IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random);
}
