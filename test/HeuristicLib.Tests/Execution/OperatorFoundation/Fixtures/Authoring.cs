namespace HEAL.HeuristicLib.Tests.ExecutionInfrastructure.OperatorFoundation.Fixtures.Authoring;

public abstract record Mutator<TCandidate, TSearchSpace, TProblem> : HEAL.HeuristicLib.Operators.Mutator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>;

public abstract record Mutator<TCandidate> : HEAL.HeuristicLib.Operators.Mutator<TCandidate>;
public abstract record StatelessMutator<TCandidate> : HEAL.HeuristicLib.Operators.StatelessMutator<TCandidate>;
public abstract record StatelessEvaluator<TCandidate> : HEAL.HeuristicLib.Operators.StatelessEvaluator<TCandidate>;
