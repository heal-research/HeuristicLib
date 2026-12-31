using HEAL.HeuristicLib.Tests.Operators.Creators;
using HEAL.HeuristicLib.Tests.Operators.Crossovers;
using HEAL.HeuristicLib.Tests.Operators.Evaluators;
using HEAL.HeuristicLib.Tests.Operators.Replacers;
using HEAL.HeuristicLib.Tests.Operators.Selectors;

namespace HEAL.HeuristicLib.Tests.Composition.Operators;

public sealed class CompositeConfigurationEqualityTests
{
    private static readonly Dictionary<string, Action> Composites = new()
    {
        [nameof(CreatorConfigurationEqualityTests.FirstOfCreator)] =
            () => CheckChildren<Creation>(children => new CreatorConfigurationEqualityTests.FirstOfCreator(children)),
        ["ChoosePerItemOperator creation"] = () => CheckChildren<Creation>(children => ChoosePerItemOperator.Create(children)),
        [nameof(CrossoverConfigurationEqualityTests.FirstOfCrossover)] =
            () => CheckChildren<Crossover>(children => new CrossoverConfigurationEqualityTests.FirstOfCrossover(children)),
        ["ChoosePerItemOperator crossover"] = () => CheckChildren<Crossover>(children => ChoosePerItemOperator.Create(children)),
        [nameof(EvaluatorConfigurationEqualityTests.FirstOfEvaluator)] =
            () => CheckChildren<Evaluation>(children => new EvaluatorConfigurationEqualityTests.FirstOfEvaluator(children)),
        [nameof(PipelineOperator)] = () => CheckChildren<Mutation>(children => new PipelineOperator<Mutation, int>(children)),
        ["ChoosePerItemOperator mutation"] = () => CheckChildren<Mutation>(children => new ChoosePerItemOperator<Mutation, int>(children)),
        [nameof(PipelineOperator)] = () => CheckChildren<Refinement>(children => new PipelineOperator<Refinement, int>(children)),
        ["ChoosePerItemOperator refinement"] = () => CheckChildren<Refinement>(children => new ChoosePerItemOperator<Refinement, int>(children)),
        [nameof(SelectorConfigurationEqualityTests.FirstOfSelector)] =
            () => CheckChildren<Selection>(children => new SelectorConfigurationEqualityTests.FirstOfSelector(children)),
        ["ChoosePerInvocationOperator selection"] = () => CheckChildren<Selection>(children => ChoosePerInvocationOperator.Create(children)),
        [nameof(ReplacerConfigurationEqualityTests.FirstOfReplacer)] =
            () => CheckChildren<Replacement>(children => new ReplacerConfigurationEqualityTests.FirstOfReplacer(children)),
        ["ChoosePerInvocationOperator replacement"] = () => CheckChildren<Replacement>(children => ChoosePerInvocationOperator.Create(children)),
        [nameof(PipelineOperator)] = () => CheckChildren<Interception<SearchState>>(children => new PipelineOperator<Interception<SearchState>, int>(children)),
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
