using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

public abstract record IntegerVectorNeighborhood<TMove> : Neighborhood<IntegerVector, IntegerVectorSearchSpace, IProblem<IntegerVector, IntegerVectorSearchSpace>, TMove>;
