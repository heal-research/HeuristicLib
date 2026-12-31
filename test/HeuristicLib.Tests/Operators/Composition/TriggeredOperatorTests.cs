using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class TriggeredOperatorTests
{
    [Fact]
    public void AppliedWhen_FollowsTheTrigger()
    {
        var mutator = Scope().Resolve(new Add(1).AppliedWhen(Trigger.EveryNthIteration(3)));

        Enumerable.Range(0, 7).Select(_ => mutator.Mutate(Vectors(0), Rng()).Numbers()[0]).ShouldBe([0, 0, 1, 0, 0, 1, 0]);
    }

    [Fact]
    public void AppliedWhen_HasAFallbackForTheOtherRoles()
    {
        var trigger = Trigger.EveryNthIteration(2);
        var crossover = Scope().Resolve(new Digits().AppliedWhen(trigger));
        var selector = Scope().Resolve(new BestSelector<RealVector>().AppliedWhen(trigger, otherwise: new WorstSelector<RealVector>()));
        var terminator = Scope().Resolve(new AfterIterationsTerminator<RealVector>(1).AppliedWhen(trigger));
        var state = Population.From(Members(1)).ToPopulationState();

        Enumerable.Range(0, 2).Select(_ => crossover.Cross(Vectors(1, 2).ToParentPairs(), Rng()).Numbers()[0]).ShouldBe([1, 12]);
        Enumerable.Range(0, 2).Select(_ => selector.Select(Members(1, 2), 1, Rng()).Numbers()[0]).ShouldBe([2, 1]);
        Enumerable.Range(0, 2).Select(_ => terminator.IsTerminalState(state, Rng())).ShouldBe([false, true]);
    }

    [Fact]
    public void AppliedWhen_CountsCallsAndNotGenerations()
    {
        // ALPS refines each layer on its own, so a trigger that counts calls fires several times per generation.
        var trigger = Trigger.EveryNthIteration(2);
        var refiner = new Halve();
        var genetic = GeneticAlgorithm.Create(new Uniform(), new RandomParent(), new Noise(), refiner: refiner.AppliedWhen(trigger), populationSize: 10, maximumGenerations: 10);
        var alps = AlpsGeneticAlgorithm.Create(new Uniform(), new RandomParent(), new Noise(), refiner: refiner.AppliedWhen(trigger), maximumGenerations: 10) with { AgeGap = 2 };

        Refinements(genetic).ShouldBe(5);
        Refinements(alps).ShouldBeGreaterThan(5);

        int Refinements<TSearchState>(IAlgorithm<RealVector, TSearchState> algorithm) where TSearchState : class, ISearchState
        {
            var counter = new Counter();
            var run = algorithm.CreateRun(Problem, Rng(), [refiner.Invocations.Counting(counter)], cancellationToken: TestContext.Current.CancellationToken);
            run.Complete();
            return (int)run.Result(counter).CurrentCount;
        }
    }

    [Fact]
    public void AnInterceptor_IsAppliedAtARateAndOnATrigger()
    {
        var state = Population.From(Members(1, 1)).ToPopulationState();
        var interceptor = new RemoveDuplicatesInterceptor<RealVector, PopulationState<RealVector>>(EqualityComparer<RealVector>.Default);
        var random = Rng();
        var atRate = Scope().Resolve(interceptor.AppliedAtRate(0.25));
        var onTrigger = Scope().Resolve(interceptor.AppliedWhen(Trigger.EveryNthIteration(4)));

        Enumerable.Range(0, 1000).Count(i => atRate.Transform(state, null, random.Fork(i)).Population.EvaluatedCandidates.Count == 1).ShouldBeInRange(200, 300);
        Enumerable.Range(0, 1000).Count(i => onTrigger.Transform(state, null, random.Fork(i)).Population.EvaluatedCandidates.Count == 1).ShouldBe(250);
    }
}
