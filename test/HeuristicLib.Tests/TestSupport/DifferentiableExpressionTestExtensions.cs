namespace HEAL.HeuristicLib.Tests.TestSupport;

internal static class DifferentiableExpressionTestExtensions
{
    extension(ExpressionTree expression)
    {
        /// <summary>Compiles for fitting. Without a table, every variable is one <see cref="double"/> per row.</summary>
        internal DifferentiableExpression CompileForFitting(DataFrame? data = null)
        {
            var names = expression.TraversePreOrder().OfType<ExpressionNode<string>>().Where(node => node.Symbol is VariableSymbol).Select(node => node.Value).Distinct();
            var schema = data?.Schema ?? new DataSchema([.. names.Select(name => new ColumnSchema(name))]);
            DifferentiableExpressionCompiler.TryCompile(new ParameterList(expression), schema, out var compiled, out var failure).ShouldBeTrue($"{failure}");
            failure.ShouldBeNull();
            return compiled;
        }
    }
}
