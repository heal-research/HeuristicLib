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
using ThiefCandidate = HEAL.HeuristicLib.Encodings.Composite.CompositeGenotype<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector>;
using ThiefSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes.RepresentationDesigns;

// Design G: exact evaluation of a component needs the context of the candidate it belongs to, but executors bind to
// one problem when a run is built (spec § 3.3). This refiner resolves its child once per candidate, in a child scope
// bound to the component problem in that candidate's context, the way a cycle resolves each turn.

/// <summary>Refines one component of each candidate with a refiner of that component, evaluating it in the candidate's context.</summary>
/// <remarks>
/// The child refiner, and every evaluator inside it, sees the composite problem's objective of the candidate with the
/// refined component in place. Its executor is built anew for each candidate and keeps nothing between candidates.
/// </remarks>
internal sealed record ContextualComponentRefiner<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Refinement, TComponent> Refiner)
    : Refiner<TCompositeCandidate, TCompositeSearchSpace>, IOperatorContract<TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public static Parameter<ContextualComponentRefiner<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Refinement, TComponent>> RefinerParameter { get; } =
        new(nameof(Refiner), static refiner => refiner.Refiner, static (refiner, value) => refiner with { Refiner = value })
        {
            ChildExecution = ComponentOperation.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [RefinerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCompositeCandidate> invariant) => ComponentOperation.Ensures(Component, Refiner, invariant);

    public ValueArray<ICandidateInvariant<TCompositeCandidate>> Requires => ComponentOperation.Requires(Component, Refiner);

    protected override IRefinementExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        return new Executor<TSearchState>(scope, Component, Refiner);
    }

    private sealed class Executor<TSearchState>(
        ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope,
        ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component,
        IOperator<Refinement, TComponent> refiner)
        : RefinementExecutor<TCompositeCandidate>
        where TSearchState : class, ISearchState
    {
        public override IReadOnlyList<TCompositeCandidate> Refine(IReadOnlyList<TCompositeCandidate> candidates, IRandomNumberGenerator random)
        {
            return [.. candidates.Select((candidate, index) => RefineInContext(candidate, random.Fork(index)))];
        }

        private TCompositeCandidate RefineInContext(TCompositeCandidate candidate, IRandomNumberGenerator random)
        {
            var problem = new ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(scope.Problem, component).InContext(candidate);
            var executor = scope.CreateChildScope().For<TComponent, TComponentSearchSpace, ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, TSearchState>(problem).Resolve(refiner);
            return component.With(candidate, executor.Refine([component.Get(candidate)], random).Single());
        }
    }
}

internal static class ContextualRefinementExtensions
{
    extension<TComponent>(IOperator<Refinement, TComponent> refiner)
    {
        /// <summary>Returns a refiner of composite candidates that refines <paramref name="component"/> with this refiner, in each candidate's context.</summary>
        public ContextualComponentRefiner<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> On<TCompositeCandidate, TCompositeSearchSpace, TComponentSearchSpace>(
            ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(component, refiner);
        }
    }
}

/// <summary>Flips one random bit.</summary>
internal sealed record FlipOneBitRefiner : SingleCandidateRefiner<BoolVector>
{
    public override BoolVector RefineCandidate(BoolVector candidate, IRandomNumberGenerator random)
    {
        var position = random.NextInt(candidate.Count);
        return [.. candidate.Select((bit, index) => index == position ? !bit : bit)];
    }
}

public sealed class ContextualRefinementDesignSpecs
{
    // A stock hill climb on bit vectors refines the packing of each candidate, judged by the full problem with that
    // candidate's tour. It never makes a candidate worse.
    [Fact]
    public void ComponentHillClimb_IsJudgedInTheContextOfEachCandidate()
    {
        var problem = new ThiefProblem(cities: 6, items: 8);
        var hillClimb = new IteratedRefiner<BoolVector>(ImprovementCheckingRefiner.Create(new FlipOneBitRefiner()), iterations: 20).On(ThiefSpace.Part2);
        var executor = ResolutionScope.Create().Resolve<ThiefCandidate, ThiefSpace, IProblem<ThiefCandidate, ThiefSpace>>(hillClimb, problem);
        var random = RandomNumberGenerator.Create(8);
        ThiefCandidate[] candidates = [new([5, 0, 4, 1, 3, 2], [false, true, false, false, true, false, false, false]), new([0, 1, 2, 3, 4, 5], [false, false, false, false, false, false, false, true])];

        var refined = executor.Refine(candidates, random);

        refined.Zip(candidates).ShouldAllBe(pair => ThiefProblem.Score(pair.First) >= ThiefProblem.Score(pair.Second));
        refined.Zip(candidates).ShouldAllBe(pair => pair.First.Part1.Equals(pair.Second.Part1));
        ThiefProblem.Score(refined[1]).ShouldBeGreaterThan(ThiefProblem.Score(candidates[1]));
    }

    // A Lamarckian memetic algorithm: the genetic algorithm continues with the refined candidates.
    [Fact]
    public void MemeticGeneticAlgorithm_RefinesThePackingOfEachOffspring()
    {
        var problem = new ThiefProblem(cities: 6, items: 8);

        var algorithm = GeneticAlgorithm.Create(
                creator: problem.SearchSpace.CombineCreators(new RandomPermutationCreator(), new RandomBoolVectorCreator()),
                crossover: problem.SearchSpace.CombineCrossover(new OrderCrossover(), new BitUniformCrossover()),
                mutator: ChoosePerItem.Create(new SwapMutator().On(ThiefSpace.Part1), new BitFlipMutator().On(ThiefSpace.Part2)),
                populationSize: 10,
                maximumGenerations: 5)
            with
        {
            Refiner = new IteratedRefiner<BoolVector>(ImprovementCheckingRefiner.Create(new FlipOneBitRefiner()), iterations: 10).On(ThiefSpace.Part2)
        };

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(9), ct: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate));
    }
}
