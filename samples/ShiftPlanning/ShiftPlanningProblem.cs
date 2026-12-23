using HEAL.HeuristicLib.Problems;


namespace HEAL.HeuristicLib.Samples.ShiftPlanning;

public enum Shift
{
    Off,
    Early,
    Late,
    Night
}

/// <summary>How many nurses each shift needs on every day.</summary>
public sealed record Demand(int Early, int Late, int Night)
{
    public int Of(Shift shift) => shift switch
    {
        Shift.Early => Early,
        Shift.Late => Late,
        Shift.Night => Night,
        _ => 0
    };
}

/// <summary>The data of one ward, as a job sends it.</summary>
public sealed record WardData(int Nurses, int Days, Demand Demand);

/// <summary>The shifts of each nurse, one per day.</summary>
public sealed record ShiftPlan(ValueArray<ValueArray<Shift>> Nurses);

public sealed record ShiftPlanSpace(int Nurses, int Days) : ISearchSpace<ShiftPlan>
{
    public bool Contains(ShiftPlan candidate)
    {
        return candidate.Nurses.Count == Nurses && candidate.Nurses.All(shifts => shifts.Count == Days);
    }
}

/// <summary>Finds a plan that staffs every shift, spares nurses short rests and shares the work evenly.</summary>
public sealed class ShiftPlanningProblem : SingleSolutionProblem<ShiftPlanningProblem, ShiftPlan, ShiftPlanSpace>
{
    private const double MissingNurse = 10;
    private const double SurplusNurse = 1;
    private const double ShortRest = 5;
    private const double UnevenDay = 1;

    private readonly WardData data;

    public ShiftPlanningProblem(WardData data) : base(SingleObjective.Minimize, new ShiftPlanSpace(data.Nurses, data.Days))
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(data.Nurses);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(data.Days);
        this.data = data;
    }

    public override ObjectiveVector Evaluate(ShiftPlan candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return new ObjectiveVector(StaffingCost(candidate) + RestCost(candidate) + FairnessCost(candidate));
    }

    private double StaffingCost(ShiftPlan plan)
    {
        var cost = 0.0;
        for (var day = 0; day < data.Days; day++)
        {
            foreach (var shift in new[] { Shift.Early, Shift.Late, Shift.Night })
            {
                var surplus = plan.Nurses.Count(shifts => shifts[day] == shift) - data.Demand.Of(shift);
                cost += surplus < 0 ? -surplus * MissingNurse : surplus * SurplusNurse;
            }
        }
        return cost;
    }

    // A shift that starts earlier than the one of the previous day leaves too little rest.
    private static double RestCost(ShiftPlan plan)
    {
        return ShortRest * plan.Nurses.Sum(shifts => shifts.Zip(shifts.Skip(1)).Count(days => days.Second != Shift.Off && days.Second < days.First));
    }

    private static double FairnessCost(ShiftPlan plan)
    {
        var workDays = plan.Nurses.Select(shifts => shifts.Count(shift => shift != Shift.Off)).ToArray();
        return UnevenDay * (workDays.Max() - workDays.Min());
    }
}
