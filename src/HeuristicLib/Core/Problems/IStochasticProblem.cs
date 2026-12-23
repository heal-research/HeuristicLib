namespace HEAL.HeuristicLib;

public interface IStochasticProblem<TCandidate, out TSearchSpace> : IProblem<TCandidate, TSearchSpace> where TSearchSpace : class, ISearchSpace<TCandidate>;
