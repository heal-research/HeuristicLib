using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration.Handwritten;

// The nudge mutator without the generator. A page shows its declarations as the generator's output with short type names.
// ParameterGeneratorTests compares the two, and AuthoringDocumentationSpecs checks that both describe the same inputs.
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
partial record NudgeMutator
{
    public static SettingParameter<NudgeMutator, double> StepParameter { get; } =
        new(nameof(Step), static owner => owner.Step, static (owner, value) => owner with { Step = value });
    public static SettingParameter<NudgeMutator, int> MovesParameter { get; } =
        new(nameof(Moves), static owner => owner.Moves, static (owner, value) => owner with { Moves = value });
    public new static IReadOnlyList<IParameter> Parameters { get; } = [StepParameter, MovesParameter];
    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];
}
#endregion nudge-handwritten-declarations
