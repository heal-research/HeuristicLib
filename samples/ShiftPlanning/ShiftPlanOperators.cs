using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Samples.ShiftPlanning;

/// <summary>Draws every shift at random.</summary>
[Configuration("Shifts.RandomPlan")]
public sealed record RandomPlan : SingleCandidateCreator<ShiftPlan, ShiftPlanSpace>
{
    public override ShiftPlan CreateCandidate(IRandomNumberGenerator random, ShiftPlanSpace searchSpace)
    {
        return new ShiftPlan([.. Enumerable.Range(0, searchSpace.Nurses).Select(_ =>
            (ValueArray<Shift>)[.. Enumerable.Range(0, searchSpace.Days).Select(_ => (Shift)random.NextInt(0, 4))])]);
    }
}

/// <summary>Takes the whole week of each nurse from either parent.</summary>
[Configuration("Shifts.MixNurses")]
public sealed record MixNurses : SingleCandidateCrossover<ShiftPlan>
{
    public override ShiftPlan CrossParents(Parents<ShiftPlan> parents, IRandomNumberGenerator random)
    {
        return new ShiftPlan([.. parents.Parent1.Nurses.Zip(parents.Parent2.Nurses, (first, second) => random.NextInt(0, 2) == 0 ? first : second)]);
    }
}

/// <summary>Draws one shift of one nurse again.</summary>
[Configuration("Shifts.ChangeShift")]
public sealed record ChangeShift : SingleCandidateMutator<ShiftPlan>
{
    public override ShiftPlan MutateCandidate(ShiftPlan parent, IRandomNumberGenerator random)
    {
        var nurse = random.NextInt(0, parent.Nurses.Count);
        var day = random.NextInt(0, parent.Nurses[nurse].Count);
        var shifts = parent.Nurses[nurse].AsImmutableArray().SetItem(day, (Shift)random.NextInt(0, 4));
        return new ShiftPlan(parent.Nurses.AsImmutableArray().SetItem(nurse, shifts));
    }
}
