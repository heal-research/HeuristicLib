using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using MixedSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes.RepresentationDesigns;

// Design D: a composite problem may contain a problem of one component, such as the traveling salesman problem inside a
// paced tour. An operator written for that problem lifts onto the component together with where to find the problem,
// and binds to it instead of to the component view.

/// <summary>Finds the problem of one component inside a composite problem.</summary>
/// <remarks>Implement it as a stateless record. The found problem's search space must be the component's search space.</remarks>
internal interface IAuxiliaryProblem<in TCompositeProblem, out TProblem>
{
    string Name => GetType().Name;

    TProblem Get(TCompositeProblem compositeProblem);
}

/// <summary>Mutates one component with a mutator written for the component's auxiliary problem.</summary>
internal sealed record AuxiliaryProblemMutator<TCompositeCandidate, TCompositeSearchSpace, TCompositeProblem, TComponent, TComponentSearchSpace, TComponentProblem>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IAuxiliaryProblem<TCompositeProblem, TComponentProblem> ComponentProblem,
    IOperator<Mutation, TComponent> Mutator)
    : Mutator<TCompositeCandidate, TCompositeSearchSpace, TCompositeProblem>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TCompositeProblem : class, IProblem<TCompositeCandidate, TCompositeSearchSpace>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
    where TComponentProblem : class, IProblem<TComponent, TComponentSearchSpace>
{
    public static Parameter<AuxiliaryProblemMutator<TCompositeCandidate, TCompositeSearchSpace, TCompositeProblem, TComponent, TComponentSearchSpace, TComponentProblem>, IOperator<Mutation, TComponent>> MutatorParameter { get; } =
        new(nameof(Mutator), static mutator => mutator.Mutator, static (mutator, value) => mutator with { Mutator = value })
        {
            ChildExecution = static execution => new ExecutionSignature(typeof(TComponentSearchSpace), typeof(TComponentProblem), execution.SearchState),
            ChildSearchSpace = static (mutator, searchSpace) => ComponentExecution.ChildSearchSpace(mutator.Component, searchSpace)
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IMutationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, TCompositeProblem, TSearchState> scope)
    {
        var problem = ComponentProblem.Get(scope.Problem);
        if (!Equals(problem.SearchSpace, Component.SearchSpace(scope.SearchSpace)))
        {
            throw new InvalidOperationException($"The {ComponentProblem.Name} problem does not search the space of the {Component.Name} component.");
        }

        var mutator = scope.For<TComponent, TComponentSearchSpace, TComponentProblem, TSearchState>(problem).Resolve(Mutator);
        return new Executor(Component, mutator);
    }

    private sealed class Executor(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, IMutationExecutor<TComponent> mutator)
        : MutationExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IRandomNumberGenerator random)
        {
            var mutated = mutator.Mutate([.. parents.Select(component.Get)], random);
            return [.. parents.Zip(mutated, component.With)];
        }
    }
}

internal static class AuxiliaryProblemExtensions
{
    extension<TComponent>(IOperator<Mutation, TComponent> mutator)
    {
        /// <summary>Returns a mutator of composite candidates that mutates <paramref name="component"/> with this mutator, bound to <paramref name="problem"/>.</summary>
        public AuxiliaryProblemMutator<TCompositeCandidate, TCompositeSearchSpace, TCompositeProblem, TComponent, TComponentSearchSpace, TComponentProblem> On<TCompositeCandidate, TCompositeSearchSpace, TCompositeProblem, TComponentSearchSpace, TComponentProblem>(
            ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component,
            IAuxiliaryProblem<TCompositeProblem, TComponentProblem> problem)
            where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
            where TCompositeProblem : class, IProblem<TCompositeCandidate, TCompositeSearchSpace>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
            where TComponentProblem : class, IProblem<TComponent, TComponentSearchSpace>
        {
            return new(component, problem, mutator);
        }
    }
}

/// <summary>Finds the traveling salesman problem of a paced tour.</summary>
internal sealed record PacedTourTours : IAuxiliaryProblem<PacedTourProblem, TravelingSalesmanProblem>
{
    public static PacedTourTours Instance { get; } = new();

    public TravelingSalesmanProblem Get(PacedTourProblem compositeProblem) => compositeProblem.Tours;
}

/// <summary>Reverses a random tour segment when the distance matrix says that shortens the tour (one 2-opt move).</summary>
internal sealed record TwoOptMoveMutator : SingleCandidateMutator<Permutation, PermutationSearchSpace, TravelingSalesmanProblem>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random, PermutationSearchSpace searchSpace, TravelingSalesmanProblem problem)
    {
        var count = parent.Count;
        var first = random.NextInt(count - 1);
        var last = random.NextInt(first + 1, count);
        var before = parent[(first + count - 1) % count];
        var after = parent[(last + 1) % count];
        var data = problem.ProblemData;
        var gain = data.GetDistance(before, parent[first]) + data.GetDistance(parent[last], after)
                   - data.GetDistance(before, parent[last]) - data.GetDistance(parent[first], after);
        if (gain <= 0)
        {
            return parent;
        }

        return [.. parent.Take(first), .. parent.Skip(first).Take(last - first + 1).Reverse(), .. parent.Skip(last + 1)];
    }
}

public sealed class AuxiliaryProblemDesignSpecs(ITestOutputHelper output)
{
    // S4: a mutator written for TravelingSalesmanProblem improves the tour of a paced tour problem with its distances.
    [Fact]
    public void OperatorOfAnAuxiliaryProblem_WorksOnItsComponent()
    {
        var problem = new PacedTourProblem(TravelingSalesmanProblem.CreateDefault());

        var algorithm = GeneticAlgorithm.Create(
            creator: problem.SearchSpace.CombineCreators(new RandomPermutationCreator(), new UniformDistributedCreator()),
            crossover: problem.SearchSpace.CombineCrossovers(new OrderCrossover(), new UniformArithmeticCrossover()),
            mutator: PipelineMutator.Create(
                new TwoOptMoveMutator().On(MixedSpace.Part1, PacedTourTours.Instance),
                new GaussianMutator(1.0, 0.1).On(MixedSpace.Part2).KeepOthers()),
            populationSize: 30,
            maximumGenerations: 40);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(6), cancellationToken: TestContext.Current.CancellationToken);

        var best = state.Population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;
        output.WriteLine($"best paced tour {best.ObjectiveVector[0]}, tour length {problem.Tours.Evaluate(best.Candidate.Part1, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken)[0]}");
        state.Population.Candidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate));
    }

    // The auxiliary problem is one object, so a mutator lifted at two sites is built once. The component view builds a
    // component problem per site, and with it the mutator.
    [Fact]
    public void AuxiliaryProblem_IsOneBindingForEveryLiftingSite()
    {
        var problem = new PacedTourProblem(TravelingSalesmanProblem.CreateDefault());
        var auxiliary = new CountingMutator(new BuildCounter());
        var view = new CountingMutator(new BuildCounter());

        Resolve(PipelineMutator.Create(auxiliary.On(MixedSpace.Part1, PacedTourTours.Instance), auxiliary.On(MixedSpace.Part1, PacedTourTours.Instance)), problem);
        Resolve(PipelineMutator.Create(view.On(MixedSpace.Part1).KeepOthers(), view.On(MixedSpace.Part1).KeepOthers()), problem);

        auxiliary.Builds.Count.ShouldBe(1);
        view.Builds.Count.ShouldBe(2);
    }

    private static void Resolve(IOperator<Mutation, CompositeCandidate<Permutation, RealVector>> mutator, PacedTourProblem problem)
    {
        ResolutionScope.Create().Resolve<CompositeCandidate<Permutation, RealVector>, MixedSpace, PacedTourProblem>(mutator, problem);
    }

    private sealed class BuildCounter
    {
        public int Count { get; set; }
    }

    // Counts how often its executor is built, and leaves candidates unchanged.
    private sealed record CountingMutator(BuildCounter Builds) : Mutator<Permutation, PermutationSearchSpace>
    {
        protected override IMutationExecutor<Permutation> CreateExecutor<TSearchState>(ResolutionScope<Permutation, PermutationSearchSpace, IProblem<Permutation, PermutationSearchSpace>, TSearchState> scope)
        {
            Builds.Count++;
            return new Unchanged();
        }

        private sealed class Unchanged : MutationExecutor<Permutation>
        {
            public override IReadOnlyList<Permutation> Mutate(IReadOnlyList<Permutation> parents, IRandomNumberGenerator random) => parents;
        }
    }
}
