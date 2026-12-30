namespace HEAL.HeuristicLib.SymbolicRegression;

public static class ExpressionTreeQueries
{
    extension(ExpressionTree expression)
    {
        public IEnumerable<ExpressionNode> FindNodesOfSymbol<TSymbol>()
            where TSymbol : Symbol
        {
            return expression.TraversePreOrder().Where(node => node.Symbol is TSymbol);
        }

        /// <summary>
        /// Returns the occurrences whose data a mutation can change. A shared parameter counts only at its first occurrence.
        /// </summary>
        public IEnumerable<ExpressionPoint> FindLocallyPerturbablePoints()
        {
            var sharedNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var point in expression.RootPoint.TraversePreOrder())
            {
                var symbol = point.Node.Symbol;
                if (symbol.SupportsLocalPerturbation
                    && (symbol is not ParameterSymbol { ParameterName: string name } || sharedNames.Add(name)))
                    yield return point;
            }
        }
    }
}
