using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

public abstract record RealVectorNeighborhood<TMove> : Neighborhood<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TMove>;
