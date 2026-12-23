using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.BoolVectors;

public abstract record BoolVectorNeighborhood<TMove> : Neighborhood<BoolVector, BoolVectorSearchSpace, IProblem<BoolVector, BoolVectorSearchSpace>, TMove>;
