using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

/// <summary>Minimizes the square of one number in [-5.12, 5.12].</summary>
internal static class CompositionFixture
{
    public static TestFunctionProblem Problem { get; } = new(new SphereFunction(1));

    public static IRandomNumberGenerator Rng(int seed = 1) => RandomNumberGenerator.Create(seed);

    public static ResolutionScope<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>> Scope(TestFunctionProblem? problem = null) =>
        ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(problem ?? Problem);

    public static RealVector[] Vectors(params double[] values) => [.. values.Select(value => new RealVector(value))];

    public static double[] Numbers(this IEnumerable<RealVector> vectors) => [.. vectors.Select(vector => vector[0])];

    public static double[] Numbers(this IEnumerable<EvaluatedCandidate<RealVector>> members) => members.Select(member => member.Candidate).Numbers();

    public static EvaluatedCandidate<RealVector>[] Members(params double[] values) =>
        [.. Vectors(values).ToEvaluated([.. values.Select(value => new ObjectiveVector(value * value))])];

    public static double[] Mutate(IOperator<Mutation, RealVector> mutator, params double[] values) => Scope().Resolve(mutator).Mutate(Vectors(values), Rng()).Numbers();

    public static double[] Refine(IOperator<Refinement, RealVector> refiner, params double[] values) => Scope().Resolve(refiner).Refine(Vectors(values), Rng()).Numbers();
}

internal sealed record Add(double Amount) : SingleCandidateMutator<RealVector>
{
    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random) => new(parent[0] + Amount);
}

internal sealed record Noise : SingleCandidateMutator<RealVector>
{
    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random) => new(parent[0] + random.NextDouble() - 0.5);
}

internal sealed record Halve : SingleCandidateRefiner<RealVector>
{
    public override RealVector RefineCandidate(RealVector candidate, IRandomNumberGenerator random) => new(candidate[0] / 2);
}

/// <summary>Moves a candidate to the nearest bound.</summary>
internal sealed record Clamp : SingleCandidateRefiner<RealVector, BoundedRealVectorSearchSpace>
{
    public override RealVector RefineCandidate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        new(Math.Clamp(candidate[0], searchSpace.GetMinimum(0), searchSpace.GetMaximum(0)));
}

internal sealed record Uniform : SingleCandidateCreator<RealVector>
{
    public override RealVector CreateCandidate(IRandomNumberGenerator random) => new(random.NextDouble());
}

internal sealed record Constant(double Value) : SingleCandidateCreator<RealVector>
{
    public override RealVector CreateCandidate(IRandomNumberGenerator random) => new(Value);
}

/// <summary>Shows both parents in the child: 10 times the first plus the second.</summary>
internal sealed record Digits : SingleCandidateCrossover<RealVector>
{
    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random) => new(10 * parents.Parent1[0] + parents.Parent2[0]);
}

internal sealed record RandomParent : SingleCandidateCrossover<RealVector>
{
    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random) => random.NextDouble() < 0.5 ? parents.Parent1 : parents.Parent2;
}
