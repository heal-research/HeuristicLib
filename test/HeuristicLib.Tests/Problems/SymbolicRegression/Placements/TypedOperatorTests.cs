using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Runs all operators on random search spaces, in which symbols do not fit everywhere.</summary>
public sealed class TypedOperatorTests
{
    private const int FormulasPerCreator = 4;

    private static readonly ISubtreeCreator[] Creators =
        [new GrowTreeCreator(), new FullTreeCreator(), new BalancedTreeCreator { Irregularity = 0.3 }, new ProbabilisticTreeCreator()];

    private static readonly SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>[] Mutators =
    [
        .. SymbolicExpressionMutators.Default, .. Creators.Select(creator => new SubtreeMutator { Creator = creator }), new SubtreeInsertionMutator(), new ChildPromotionMutator()
    ];

    private static readonly SubtreeCrossover[] Crossovers = [new(), new() { DestinationSelection = PointSelection.PreferInternalNodes(0.9), DonorSelection = PointSelection.PreferInternalNodes(0.9) }];

    [Theory]
    [InlineData(false, 250)]
    [InlineData(true, 25)]
    public void EveryResult_FitsToTheSearchSpace(bool hasLargeArrays, int spaceCount)
    {
        var random = RandomNumberGenerator.Create(2027);
        var (emptyCount, createdCount, failedCount, changedCount) = (0, 0, 0, 0);
        for (var count = 0; count < spaceCount;)
        {
            var searchSpace = TypedSearchSpaces.Create(random, hasLargeArrays);
            if (!searchSpace.HasPlacementRestrictions)
                continue;

            // Without any known formula, all operators are without a purpose. Another one can still be possible.
            if (searchSpace.GetRootPlacement().CreateBuilder().ProjectedMinimumLength == int.MaxValue)
            {
                emptyCount++;
                continue;
            }

            count++;
            var formulas = new List<ExpressionTree>();
            foreach (var creator in Creators.OfType<IConfigurationNode>().Concat(CreateLimitedCreators(searchSpace, random)))
            {
                var isValid = SearchConfigurationValidation.Validate(creator, searchSpace).IsValid;
                try
                {
                    formulas.AddRange(Create(creator, searchSpace, random));
                    // The check also reports a ramp that ends above the deepest possible formula.
                    (isValid || creator is RampedHalfAndHalfTreeCreator).ShouldBeTrue($"{creator} works in {searchSpace}");
                }
                catch (RetryableOperationException)
                {
                    // Only a search space with too many types or with a symbol that draws data can disappoint after the check.
                    (isValid && searchSpace.KnowsAllTypes).ShouldBeFalse($"{creator} in {searchSpace}");
                    failedCount += isValid ? 1 : 0;
                }
            }

            formulas.ForEach(searchSpace.ShouldFit);
            createdCount += formulas.Count;
            foreach (var parent in formulas.ToArray())
            {
                foreach (var mutator in Mutators)
                    Check(parent, mutator.MutateCandidate(parent, random, searchSpace));
                foreach (var crossover in Crossovers)
                {
                    var other = formulas[random.NextInt(formulas.Count)];
                    Check(parent, crossover.CrossParents(new Parents<ExpressionTree>(parent, other), random, searchSpace));
                }
            }

            void Check(ExpressionTree parent, ExpressionTree child)
            {
                searchSpace.ShouldFit(child);
                changedCount += child.Equals(parent) ? 0 : 1;
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine(
            $"{spaceCount} spaces, {emptyCount} without a formula, {failedCount} creators without a result, {createdCount} formulas, "
            + $"{changedCount} of {createdCount * (Mutators.Length + Crossovers.Length)} results differ from the parent");
        // A few large ones can all have formulas.
        if (!hasLargeArrays)
            emptyCount.ShouldBeGreaterThan(0);
        createdCount.ShouldBeGreaterThan(spaceCount * FormulasPerCreator * 5);
        changedCount.ShouldBeGreaterThan(createdCount * (Mutators.Length + Crossovers.Length) / 3);
    }

    private static IConfigurationNode[] CreateLimitedCreators(ExpressionTreeSearchSpace searchSpace, IRandomNumberGenerator random)
    {
        var (first, second) = (random.NextInt(1, searchSpace.MaximumDepth + 1), random.NextInt(1, searchSpace.MaximumDepth + 1));
        return
        [
            new GrowTreeCreator { MaximumDepth = first },
            new FullTreeCreator { Depth = first },
            new RampedHalfAndHalfTreeCreator(),
            new RampedHalfAndHalfTreeCreator { MinimumDepth = Math.Min(first, second), MaximumDepth = Math.Max(first, second) }
        ];
    }

    private static IEnumerable<ExpressionTree> Create(
        IConfigurationNode creator, ExpressionTreeSearchSpace searchSpace, IRandomNumberGenerator random)
    {
        return creator switch
        {
            RampedHalfAndHalfTreeCreator ramped => ramped.Create(FormulasPerCreator, random, searchSpace),
            SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace> single =>
                Enumerable.Range(0, FormulasPerCreator).Select(_ => single.CreateCandidate(random, searchSpace)).ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(creator))
        };
    }
}
