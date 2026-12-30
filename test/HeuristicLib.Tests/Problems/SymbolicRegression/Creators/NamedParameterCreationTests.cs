using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Creators;

/// <summary>Checks that every creator gives the shared numbers of a new expression one value each.</summary>
public sealed class NamedParameterCreationTests
{
    private const int ExpressionCount = 50;

    private static readonly ExpressionTreeSearchSpace SearchSpace = new(15, 4,
    [
        Symbols.Addition,
        Symbols.Define("line", x => ExpressionDraft.Parameter(Symbols.Parameter("slope", new UniformDoubleDistribution(0.0, 1.0))) * x),
        Symbols.Parameter("k", new UniformDoubleDistribution(10.0, 20.0)),
        Symbols.Parameter(new UniformDoubleDistribution(30.0, 40.0))
    ]);

    public static TheoryData<string> CreatorNames => [.. Creators.Keys];

    private static readonly Dictionary<string, Func<IRandomNumberGenerator, IReadOnlyList<ExpressionTree>>> Creators = new()
    {
        ["balanced"] = random => CreateEach(new BalancedTreeCreator(), random),
        ["full"] = random => CreateEach(new FullTreeCreator(), random),
        ["grow"] = random => CreateEach(new GrowTreeCreator(), random),
        ["probabilistic"] = random => CreateEach(new ProbabilisticTreeCreator(), random),
        ["ramped half and half"] = random => new RampedHalfAndHalfTreeCreator().Create(ExpressionCount, random, SearchSpace)
    };

    [Theory]
    [MemberData(nameof(CreatorNames))]
    public void CreateCandidate_InitializesEveryNumberByItsDeclaration(string creatorName)
    {
        var expressions = Creators[creatorName](RandomNumberGenerator.Create(7));

        expressions.ShouldAllBe(expression => SearchSpace.Contains(expression));
        expressions.ShouldAllBe(expression => double.IsFinite(expression.EvaluateSingleRow()));
        foreach (var parameter in expressions.SelectMany(expression => expression.GetParameters<double>()))
        {
            var minimum = parameter.Name switch { "slope" => 0.0, "k" => 10.0, _ => 30.0 };
            parameter.Value.ShouldBeInRange(minimum, minimum + 10.0);
        }

        // Some expression must use k more than once, or the last check would be empty.
        expressions.ShouldContain(expression => expression.FindNodesOfSymbol<ParameterSymbol<double>>().Count(node => ((ParameterSymbol<double>)node.Symbol).ParameterName == "k") > 1);
        expressions.ShouldAllBe(expression => expression.GetParameters().Count(parameter => parameter.Name == "k") <= 1);
    }

    private static IReadOnlyList<ExpressionTree> CreateEach(SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace> creator, IRandomNumberGenerator random) =>
        [.. Enumerable.Range(0, ExpressionCount).Select(index => creator.CreateCandidate(random.Fork((ulong)index), SearchSpace))];
}
