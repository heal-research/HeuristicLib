using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.RealVectors;

public abstract class RealVectorProblem<TSelf>(ObjectiveDirections objective, BoundedRealVectorSearchSpace searchSpace)
    : SingleSolutionProblem<TSelf, RealVector, BoundedRealVectorSearchSpace>(objective, searchSpace)
    where TSelf : RealVectorProblem<TSelf>;
