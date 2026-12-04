using HEAL.HeuristicLib.Tests.Operators.Creators;
using HEAL.HeuristicLib.Tests.Operators.Crossovers;
using HEAL.HeuristicLib.Tests.Operators.Evaluators;
using HEAL.HeuristicLib.Tests.Operators.Replacers;
using HEAL.HeuristicLib.Tests.Operators.Selectors;

namespace HEAL.HeuristicLib.Tests.Operators;

public sealed class CompositeConfigurationEqualityTests
{
    private static readonly Dictionary<string, Action> Composites = new()
    {
        [nameof(CreatorConfigurationEqualityTests.FirstOfCreator)] =
            () => CheckChildren<Creation>(children => new CreatorConfigurationEqualityTests.FirstOfCreator(children)),
        ["ChoosePerItem creation"] = () => CheckChildren<Creation>(children => ChoosePerItem.Create(children)),
        [nameof(CrossoverConfigurationEqualityTests.FirstOfCrossover)] =
            () => CheckChildren<Crossover>(children => new CrossoverConfigurationEqualityTests.FirstOfCrossover(children)),
        ["ChoosePerItem crossover"] = () => CheckChildren<Crossover>(children => ChoosePerItem.Create(children)),
        [nameof(EvaluatorConfigurationEqualityTests.FirstOfEvaluator)] =
            () => CheckChildren<Evaluation>(children => new EvaluatorConfigurationEqualityTests.FirstOfEvaluator(children)),
        [nameof(PipelineMutator)] = () => CheckChildren<Mutation>(children => new PipelineMutator<int>(children)),
        ["ChoosePerItem mutation"] = () => CheckChildren<Mutation>(children => new ChoosePerItem<Mutation, int>(children)),
        [nameof(PipelineRefiner)] = () => CheckChildren<Refinement>(children => new PipelineRefiner<int>(children)),
        ["ChoosePerItem refinement"] = () => CheckChildren<Refinement>(children => new ChoosePerItem<Refinement, int>(children)),
        [nameof(SelectorConfigurationEqualityTests.FirstOfSelector)] =
            () => CheckChildren<Selection>(children => new SelectorConfigurationEqualityTests.FirstOfSelector(children)),
        ["ChoosePerInvocation selection"] = () => CheckChildren<Selection>(children => ChoosePerInvocation.Create(children)),
        [nameof(ReplacerConfigurationEqualityTests.FirstOfReplacer)] =
            () => CheckChildren<Replacement>(children => new ReplacerConfigurationEqualityTests.FirstOfReplacer(children)),
        ["ChoosePerInvocation replacement"] = () => CheckChildren<Replacement>(children => ChoosePerInvocation.Create(children)),
        [nameof(PipelineInterceptor)] = () => CheckChildren<Interception<SearchState>>(children => new PipelineInterceptor<int, SearchState>(children)),
        [nameof(AnyTerminator)] = () => CheckChildren<Termination>(children => new AnyTerminator<int>(children)),
    };

    public static TheoryData<string> CompositeKinds => new(Composites.Keys);

    [Theory]
    [MemberData(nameof(CompositeKinds))]
    public void Children_AreSnapshottedAndComparedInOrder(string composite)
    {
        Should.NotThrow(Composites[composite]);
    }

    private static void CheckChildren<TOperation>(
        Func<IReadOnlyList<IOperator<TOperation, int>>, MultiOperator<TOperation, int>> create)
        where TOperation : IOperation<TOperation>
    {
        var first = new ChildConfiguration<TOperation>(1);
        var second = new ChildConfiguration<TOperation>(2);
        var children = new List<IOperator<TOperation, int>> { first, second };
        var composite = create(children);
        var equal = create([new ChildConfiguration<TOperation>(1), new ChildConfiguration<TOperation>(2)]);

        children.Clear();

        composite.ChildOperators.ShouldBe([first, second]);
        composite.ShouldBe(equal);
        composite.GetHashCode().ShouldBe(equal.GetHashCode());
        composite.ShouldNotBe(create([second, first]));
        composite.ShouldNotBe(create([first, new ChildConfiguration<TOperation>(3)]));
        composite.ShouldNotBe(create([first]));
    }

    private sealed record ChildConfiguration<TOperation>(int Value) : Operator<TOperation, int>
        where TOperation : IOperation<TOperation>
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            throw new NotSupportedException();
        }
    }
}
