using HEAL.HeuristicLib.MachineLearning.Legacy;

namespace HEAL.HeuristicLib.SymbolicRegression.Legacy;

public interface ISymbolicDataAnalysisExpressionTreeInterpreter
{
    IEnumerable<double> GetSymbolicExpressionTreeValues(SymbolicExpressionTree tree, Dataset dataset, Range partition) =>
      GetSymbolicExpressionTreeValues(tree, dataset, partition.Enumerate());

    IEnumerable<double> GetSymbolicExpressionTreeValues(SymbolicExpressionTree tree, Dataset dataset, IEnumerable<int> rows);
}
