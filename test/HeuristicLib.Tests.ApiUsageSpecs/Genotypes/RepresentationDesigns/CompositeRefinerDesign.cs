using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using ThiefCandidate = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector>;
using ThiefSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes.RepresentationDesigns;

// The library has composite creators, crossovers and mutators. Slots are open to every operation, so an author can write a
// composite operator for another role with the same public members. This one refines components and keeps the others.

/// <summary>Refines the component of each slot with the refiner in that slot.</summary>
internal sealed record CompositeRefiner<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentSlot<Refinement, TCompositeCandidate, TCompositeSearchSpace>> Slots)
    : Refiner<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeRefiner<TCompositeCandidate, TCompositeSearchSpace>, ComponentSlot<Refinement, TCompositeCandidate, TCompositeSearchSpace>> SlotsParameter { get; } =
        new(nameof(Slots), static refiner => refiner.Slots, static (refiner, value) => refiner with { Slots = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SlotsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(Slots.Select(slot => slot.Component).Distinct().Count() == Slots.Count, SlotsParameter, "must hold only one refiner per component");
    }

    protected override IRefinementExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var resolver = new SlotResolver<TSearchState>(scope);
        return new Executor([.. Slots.Select(slot => slot.Accept(resolver))]);
    }

    // Reads a component of the original candidates and writes it, refined, into the results so far.
    private delegate IReadOnlyList<TCompositeCandidate> RefineSlot(IReadOnlyList<TCompositeCandidate> candidates, IReadOnlyList<TCompositeCandidate> results, IRandomNumberGenerator random);

    private sealed class Executor(IReadOnlyList<RefineSlot> slots) : RefinementExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Refine(IReadOnlyList<TCompositeCandidate> candidates, IRandomNumberGenerator random)
        {
            return slots.Index().Aggregate(candidates, (results, slot) => slot.Item(candidates, results, random.Fork(slot.Index)));
        }
    }

    private sealed class SlotResolver<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        : IComponentSlotVisitor<Refinement, TCompositeCandidate, TCompositeSearchSpace, RefineSlot>
        where TSearchState : class, ISearchState
    {
        public RefineSlot Visit<TComponent, TComponentSearchSpace>(ComponentSlot<Refinement, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> slot)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            var refiner = ComponentExecution.Scope(scope, slot.Component).Resolve(slot.Operator);
            return (candidates, results, random) =>
            {
                var refined = refiner.Refine([.. candidates.Select(slot.Component.Get)], random);
                if (refined.Count != candidates.Count)
                {
                    throw new InvalidOperationException($"The refiner of the component {slot.Component.Name} returned {refined.Count} results for {candidates.Count} candidates.");
                }

                return [.. results.Zip(refined, slot.Component.With)];
            };
        }
    }
}

public sealed class CompositeRefinerDesignSpecs
{
    [Fact]
    public void CompositeOperatorOfAnotherRole_RunsTheOperatorInEachSlotOnItsComponent()
    {
        var problem = new ThiefProblem(cities: 3, items: 2);
        var refiner = new CompositeRefiner<ThiefCandidate, ThiefSpace>([new ReverseRefiner().On(ThiefSpace.Part1), new ClearRefiner().On(ThiefSpace.Part2)]);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<ThiefCandidate, ThiefSpace, ThiefProblem>(refiner, problem);

        var refined = executor.Refine([new ThiefCandidate([0, 1, 2], [true, true])], RandomNumberGenerator.Create(0));

        refined.ShouldBe([new ThiefCandidate([2, 1, 0], [false, false])]);
    }

    private sealed record ReverseRefiner : SingleCandidateRefiner<Permutation>
    {
        public override Permutation RefineCandidate(Permutation candidate, IRandomNumberGenerator random) => new(candidate.Reverse());
    }

    private sealed record ClearRefiner : SingleCandidateRefiner<BoolVector>
    {
        public override BoolVector RefineCandidate(BoolVector candidate, IRandomNumberGenerator random) => [.. candidate.Select(_ => false)];
    }
}
