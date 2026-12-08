using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

/// <summary>The problem of finding the values of a <see cref="Tunable{TConfiguration}"/> whose configuration scores best.</summary>
/// <remarks>A candidate encodes the varied values. <see cref="Tunable{TConfiguration}.Decode"/> returns its configuration.</remarks>
public sealed class TunableProblem<TConfiguration>
    : SingleSolutionProblem<TunableProblem<TConfiguration>, CompositeCandidate<RealVector, IntegerVector>, CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>>
    where TConfiguration : class, IConfigurationNode
{
    private readonly Tunable<TConfiguration> tunable;
    private readonly Func<TConfiguration, IRandomNumberGenerator, CancellationToken, ObjectiveVector> score;

    public TunableProblem(Tunable<TConfiguration> tunable, ObjectiveDirections objective, Func<TConfiguration, IRandomNumberGenerator, CancellationToken, ObjectiveVector> score)
        : base(objective, tunable.SearchSpace)
    {
        this.tunable = tunable;
        this.score = score;
    }

    public override ObjectiveVector Evaluate(CompositeCandidate<RealVector, IntegerVector> candidate, IRandomNumberGenerator random)
    {
        return Evaluate(candidate, random, CancellationToken.None);
    }

    public override ObjectiveVector Evaluate(CompositeCandidate<RealVector, IntegerVector> candidate, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return score(tunable.Decode(candidate), random, cancellationToken);
    }
}
