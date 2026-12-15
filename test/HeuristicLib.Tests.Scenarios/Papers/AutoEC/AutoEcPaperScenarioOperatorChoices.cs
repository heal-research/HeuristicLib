using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    private static IReadOnlyList<AutoEcOperatorChoice<IOperator<Crossover, TCandidate>>> CreateCrossoverChoices<TCandidate>(
        IReadOnlyList<AutoEcOperatorChoice<IOperator<Crossover, TCandidate>>> choices) =>
    [
        .. choices,
        new(nameof(ChoosePerItem), ChoosePerItem.Create<Crossover, TCandidate>(choices.Select(choice => choice.Operator).ToArray()))
    ];

    private static IReadOnlyList<AutoEcOperatorChoice<IOperator<Mutation, TCandidate>>> CreateMutatorChoices<TCandidate>(
        IReadOnlyList<AutoEcOperatorChoice<IOperator<Mutation, TCandidate>>> choices) =>
    [
        .. choices,
        new(nameof(ChoosePerItem), ChoosePerItem.Create<Mutation, TCandidate>(choices.Select(choice => choice.Operator).ToArray()))
    ];

    private static IReadOnlyList<AutoEcOperatorChoice<IOperator<Crossover, Permutation>>> CreatePermutationCrossoverChoices() =>
        CreateCrossoverChoices<Permutation>([
            new(nameof(EdgeRecombinationCrossover), new EdgeRecombinationCrossover()),
            new(nameof(OrderCrossover), new OrderCrossover()),
            new(nameof(CosaCrossover), new CosaCrossover()),
            new(nameof(CyclicCrossover), new CyclicCrossover()),
            new(nameof(CyclicCrossover2), new CyclicCrossover2()),
            new(nameof(MaximalPreservativeCrossover), new MaximalPreservativeCrossover()),
            new(nameof(OrderBasedCrossover), new OrderBasedCrossover()),
            new(nameof(OrderCrossover2), new OrderCrossover2()),
            new(nameof(PartiallyMatchedCrossover), new PartiallyMatchedCrossover()),
            new(nameof(PositionBasedCrossover), new PositionBasedCrossover()),
            new(nameof(UniformLikeCrossover), new UniformLikeCrossover())
        ]);

    private static IReadOnlyList<AutoEcOperatorChoice<IOperator<Mutation, Permutation>>> CreatePermutationMutatorChoices() =>
        CreateMutatorChoices<Permutation>([
            new(nameof(InversionMutator), new InversionMutator()),
            new(nameof(SwapMutator), new SwapMutator()),
            new(nameof(InsertionMutator), new InsertionMutator()),
            new(nameof(ScrambleMutator), new ScrambleMutator()),
            new(nameof(Swap3Mutator), new Swap3Mutator()),
            new(nameof(TranslocationMutator), new TranslocationMutator()),
            new(nameof(TranslocationInversionMutator), new TranslocationInversionMutator())
        ]);
}
