using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

/// <summary>Chained calls make one list and not nested pairs.</summary>
public sealed class ListJoiningTests
{
    private static readonly Add A = new(1);
    private static readonly Add B = new(2);
    private static readonly Add C = new(3);
    private static readonly Add D = new(4);

    [Fact]
    public void Then_OnAPipeline_AddsToItsList()
    {
        A.Then(B).Then(C, D).ShouldBe(PipelineOperator.Create(A, B, C, D));
    }

    [Fact]
    public void Then_AlsoJoinsThroughAnInterfaceVariable()
    {
        IOperator<Mutation, RealVector> pipeline = A.Then(B);

        pipeline.Then(C).ShouldBe(PipelineOperator.Create(A, B, C));
    }

    [Fact]
    public void Then_KeepsAPipelineArgumentAndANamedPipelineAsOneStep()
    {
        A.Then(B.Then(C)).ChildOperators.Count.ShouldBe(2);
        A.Then(B).Named("both").Then(C).ChildOperators.Count.ShouldBe(2);
        PipelineOperator.Create(A.Then(B), C).ChildOperators.Count.ShouldBe(2);
    }

    [Fact]
    public void Then_LeavesTheOriginalPipelineUnchanged()
    {
        var original = A.Then(B);

        original.Then(C);

        original.ShouldBe(PipelineOperator.Create(A, B));
    }

    [Fact]
    public void ALongChain_CanBeSaved()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(PipelineOperator).Assembly);
        IOperator<Mutation, RealVector> chain = new GaussianMutator(1.0, 0.1);
        for (var step = 0; step < 100; step++)
            chain = chain.Then(new GaussianMutator(1.0, 0.1));

        var json = ConfigurationJson.Write(catalog.Export(chain));

        catalog.Build(ConfigurationJson.Read(json), typeof(IOperator<Mutation, RealVector>)).ShouldBe(chain);
    }

    [Fact]
    public void CycleWith_OnACycle_GivesEveryOperatorTheSameTurn()
    {
        var cycle = A.CycleWith(B).CycleWith(C);

        cycle.ShouldBe(CycleOperator.Create(A, B, C));
        Turns(cycle, 6).ShouldBe([1, 2, 3, 1, 2, 3]);
    }

    [Fact]
    public void CycleWith_OnACycle_KeepsItsTrigger()
    {
        Turns(A.CycleWith(B, Trigger.EveryNthIteration(2)).CycleWith(C), 7).ShouldBe([1, 1, 2, 2, 3, 3, 1]);
    }

    [Fact]
    public void CycleWith_AndATrigger_StartsANewCycleAroundTheFirst()
    {
        var cycle = A.CycleWith(B).CycleWith(C, Trigger.EveryNthIteration(3));

        cycle.ChildOperators.Count.ShouldBe(2);
        // The inner cycle continues where its last turn ended.
        Turns(cycle, 9).ShouldBe([1, 2, 1, 3, 3, 3, 2, 1, 2]);
    }

    [Fact]
    public void BestOf_ACycle_TriesEveryOperatorOnce()
    {
        // From 10, the steps lead to 9, 7 and 11. The best is the one closest to 0.
        Mutate(new Add(-1).CycleWith(new Add(-3), new Add(1)).BestOf(3), 10).ShouldBe([7]);
    }

    [Fact]
    public void OrAndAnd_JoinOnlyTheirOwnKind()
    {
        var first = new AfterIterationsTerminator<RealVector>(1);
        var second = new AfterIterationsTerminator<RealVector>(2);
        var third = new AfterIterationsTerminator<RealVector>(3);

        first.Or(second).Or(third).ShouldBe(AnyTerminator.Create(first, second, third));
        first.And(second).And(third).ShouldBe(AllTerminator.Create(first, second, third));
        first.Or(second).And(third).ShouldBe(AllTerminator.Create(first.Or(second), third));
    }

    private static double[] Turns(IOperator<Mutation, RealVector> mutator, int calls)
    {
        var executor = Scope().Resolve(mutator);
        return [.. Enumerable.Range(0, calls).Select(_ => executor.Mutate(Vectors(0), Rng()).Numbers()[0])];
    }
}
