using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Runs all operators in random search spaces with grammars, rules and types. An own check judges every result.</summary>
public sealed class RestrictedOperatorTests
{
    private const int SpaceCount = 300;
    private const int FormulasPerCreator = 4;

    private static readonly ISubtreeCreator[] Creators =
        [new GrowTreeCreator(), new FullTreeCreator(), new BalancedTreeCreator { Irregularity = 0.3 }, new ProbabilisticTreeCreator(), new LeftToRightCreator()];

    private static readonly SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>[] Mutators =
    [
        .. SymbolicExpressionMutators.Default, .. Creators.Select(creator => new SubtreeMutator { Creator = creator }),
        new SubtreeMutator { PointSelection = PointSelection.Prefer(new DeepestFirst()) },
        new SubtreeInsertionMutator(), new SubtreeInsertionMutator { PointSelection = PointSelection.PreferInternalNodes(0.9) },
        new ChildPromotionMutator(), new ChildPromotionMutator { PointSelection = new LastOne() }
    ];

    private static readonly SubtreeCrossover[] Crossovers =
    [
        new(),
        new() { DestinationSelection = PointSelection.PreferInternalNodes(0.9), DonorSelection = PointSelection.PreferInternalNodes(0.9) },
        new() { DonorSelection = PointSelection.Prefer(new DeepestFirst()).ThenSelectWith(new LastOne()) }
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryResult_FollowsTheGrammarAndTheRules(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(2027);
        var (creatorCount, failedCount, createdCount, childCount) = (0, 0, 0, 0);
        var changedCounts = new Dictionary<string, int>();
        foreach (var space in RestrictedSpace.Draw(world, random, SpaceCount, maximumLength: 20, maximumDepth: 7))
        {
            var searchSpace = space.SearchSpace;
            var formulas = new List<ExpressionTree>();
            foreach (var create in CreateCreators(random, searchSpace))
            {
                creatorCount++;
                try
                {
                    for (var i = 0; i < FormulasPerCreator; i++)
                        formulas.Add(Check(create()));
                }
                catch (RetryableOperationException)
                {
                    // Many of these search spaces are empty, or have no formula of a certain form.
                    failedCount++;
                }
            }

            createdCount += formulas.Count;
            foreach (var parent in formulas.ToArray())
            {
                foreach (var (index, mutator) in Mutators.Index())
                    Vary($"{index} {mutator.GetType().Name}", parent, mutator.MutateCandidate(parent, random, searchSpace));
                foreach (var (index, crossover) in Crossovers.Index())
                {
                    var other = formulas[random.NextInt(formulas.Count)];
                    Vary($"{index} {nameof(SubtreeCrossover)}", parent, crossover.CrossParents(new Parents<ExpressionTree>(parent, other), random, searchSpace));
                }
            }

            void Vary(string name, ExpressionTree parent, ExpressionTree child)
            {
                Check(child);
                childCount++;
                changedCounts[name] = changedCounts.GetValueOrDefault(name) + (child.Equals(parent) ? 0 : 1);
            }

            ExpressionTree Check(ExpressionTree tree)
            {
                space.IsValid(tree).ShouldBeTrue(tree.ToInfixString());
                return tree;
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine(
            $"{SpaceCount} spaces, {failedCount} of {creatorCount} creators without a result, {createdCount} formulas, {childCount} children; changed: "
            + string.Join(", ", changedCounts.Select(entry => $"{entry.Key} {(double)entry.Value / createdCount:P0}")));
        createdCount.ShouldBeGreaterThan(SpaceCount * FormulasPerCreator);
        changedCounts.Values.ShouldAllBe(count => count > createdCount / 20);
    }

    private static IEnumerable<Func<ExpressionTree>> CreateCreators(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        return Creators.OfType<SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>>()
            .Select(Func<ExpressionTree> (creator) => () => creator.CreateCandidate(random, searchSpace))
            .Append(() => new RampedHalfAndHalfTreeCreator().Create(1, random, searchSpace)[0]);
    }

    /// <summary>A creator from outside the library, which knows nothing about grammars and rules.</summary>
    private sealed record LeftToRightCreator : ISubtreeCreator
    {
        public bool TryCreateSubtree(IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree)
        {
            subtree = null;
            var builder = placement.CreateBuilder(targetLength: 7);
            while (builder.Pending.Count > 0)
            {
                if (!builder.TryExpand(builder.Pending[0], random))
                    return false;
            }

            return builder.TryBuild(out subtree);
        }
    }

    private sealed record DeepestFirst : IExpressionPointPreference
    {
        public void Rank(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities)
        {
            for (var i = 0; i < priorities.Length; i++)
                priorities[i] = candidates[i].Depth;
        }
    }

    private sealed record LastOne : IExpressionPointSelector
    {
        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination) => candidates.Count - 1;
    }
}
