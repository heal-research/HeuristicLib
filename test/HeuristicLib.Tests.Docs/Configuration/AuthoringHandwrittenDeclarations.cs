using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration.Handwritten;

/// <summary>The authoring page's nudge mutator without the generator. The page shows only its declarations.</summary>
/// <remarks><c>AuthoringDocumentationSpecs</c> checks that both forms describe the same inputs.</remarks>
[Configuration("Example.HandwrittenNudgeMutator")]
public sealed partial record NudgeMutator : SingleCandidateMutator<RealVector>
{
    public NudgeMutator(double step, int moves = 1)
    {
        Step = step;
        Moves = moves;
    }

    public double Step { get; init; }

    public int Moves { get; init; }

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random)
    {
        double[] elements = [.. parent];
        for (var move = 0; move < Moves && elements.Length > 0; move++)
        {
            elements[random.NextInt(elements.Length)] += random.NextBool() ? Step : -Step;
        }

        return RealVector.FromOwnedArray(elements);
    }
}

#region nudge-handwritten-declarations
public sealed partial record NudgeMutator
{
    public static Parameter<NudgeMutator, double> StepParameter { get; } =
        new(nameof(Step), static mutator => mutator.Step, static (mutator, value) => mutator with { Step = value });

    public static Parameter<NudgeMutator, int> MovesParameter { get; } =
        new(nameof(Moves), static mutator => mutator.Moves, static (mutator, value) => mutator with { Moves = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [StepParameter, MovesParameter];

    public override IReadOnlyList<IParameter> GetParameters()
    {
        return [.. base.GetParameters(), .. Parameters];
    }
}
#endregion nudge-handwritten-declarations
