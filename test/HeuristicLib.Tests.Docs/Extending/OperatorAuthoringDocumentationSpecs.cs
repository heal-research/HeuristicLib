#region adjacent-swap-imports
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;
#endregion adjacent-swap-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

#region adjacent-swap-mutator
public sealed record AdjacentSwapMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(
        Permutation parent,
        IRandomNumberGenerator random)
    {
        if (parent.Count < 2)
        {
            return parent;
        }

        var index = random.NextInt(parent.Count - 1);
        return parent.Swap(index, index + 1);
    }
}
#endregion adjacent-swap-mutator

public sealed partial record BestOfSeveralCreator : SingleCandidateCreator<RealVector, BoundedRealVectorSearchSpace>
{
    public required RealVector Center { get; init; }

    public int Attempts { get; init; } = 10;

    #region operator-validation
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(Attempts > 0, AttemptsParameter, "must be positive");
        if (context.SearchSpace is BoundedRealVectorSearchSpace searchSpace)
        {
            context.Require(Center.Count == searchSpace.Length, CenterParameter,
                $"must have the search space's length {searchSpace.Length}", code: "sampling.center-length");
        }
    }
    #endregion operator-validation

    // Returns the sample closest to the center.
    public override RealVector CreateCandidate(IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace)
    {
        return Enumerable.Range(0, Attempts)
            .Select(_ => random.NextRealVectorUniform(searchSpace))
            .MinBy(sample => sample.Zip(Center, (x, center) => (x - center) * (x - center)).Sum())!;
    }
}

#region operator-validation-parameters
public sealed partial record BestOfSeveralCreator
{
    public static Parameter<BestOfSeveralCreator, RealVector> CenterParameter { get; } =
        new(nameof(Center), static creator => creator.Center, static (creator, value) => creator with { Center = value });

    public static Parameter<BestOfSeveralCreator, int> AttemptsParameter { get; } =
        new(nameof(Attempts), static creator => creator.Attempts, static (creator, value) => creator with { Attempts = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [CenterParameter, AttemptsParameter];

    public override IReadOnlyList<IParameter> GetParameters()
    {
        return [.. base.GetParameters(), .. Parameters];
    }
}
#endregion operator-validation-parameters

public sealed class OperatorAuthoringDocumentationSpecs
{
    [Fact]
    public void AnInvalidSettingIsReportedWithItsPath()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var valid = HillClimber.Create(
            new BestOfSeveralCreator { Center = [0, 0] }, new GaussianMutator(positions: 1.0, mutationStrength: 0.1));

        MessageFor(new BestOfSeveralCreator { Center = [0, 0], Attempts = 0 }).ShouldContain("Creator.Attempts: must be positive, but is 0");
        MessageFor(new BestOfSeveralCreator { Center = [0, 0, 0] }).ShouldContain("Creator.Center: must have the search space's length 2");
        (valid with { Creator = new BestOfSeveralCreator { Center = [0, 0, 0] } }).Validate(problem).Diagnostics
            .ShouldHaveSingleItem().Code.ShouldBe("sampling.center-length");
        Should.NotThrow(() => valid.CreateRun(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken));

        string MessageFor(BestOfSeveralCreator creator) =>
            Should.Throw<Exception>(() => (valid with { Creator = creator }).CreateRun(
                problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken)).Message;
    }

    [Fact]
    public async Task TheAdjacentSwapMutatorFillsAMutatorSlot()
    {
        var problem = FuncProblem.Create(
            (Permutation tour) => tour.Select((city, position) => Math.Abs(city - position)).Sum(),
            new PermutationSearchSpace(6),
            SingleObjective.Minimize);

        #region adjacent-swap-usage
        var algorithm = GeneticAlgorithm.For(problem) with
        {
            Mutator = new AdjacentSwapMutator(),
            MutationRate = 0.1
        };
        #endregion adjacent-swap-usage

        var finalState = await (algorithm with { PopulationSize = 10, MaximumGenerations = 5 })
            .RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken);
        finalState.Population.EvaluatedCandidates
            .ShouldAllBe(evaluated => evaluated.Candidate.Order().SequenceEqual(Enumerable.Range(0, 6)));
    }

    [Fact]
    public void TheAdjacentSwapMutatorSwapsNeighbors()
    {
        var parent = new Permutation(0, 1, 2, 3, 4);

        var child = new AdjacentSwapMutator().MutateCandidate(parent, RandomNumberGenerator.Create(seed: 7));

        var changed = Enumerable.Range(0, parent.Count).Where(position => child[position] != parent[position]).ToArray();
        changed.Length.ShouldBe(2);
        (changed[1] - changed[0]).ShouldBe(1);
    }
}
