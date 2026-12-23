namespace HEAL.HeuristicLib.Server;

/// <summary>Decides which of the waiting runs start next.</summary>
/// <remarks>
/// Projects share the processor cores equally, however many runs each of them submits. Within a project, the runs of a higher
/// priority come first. Runs of the same priority share the cores equally between their users, and each user's oldest run is first.
/// The memory only limits how many runs execute at once.
/// </remarks>
public static class StartOrder
{
    /// <summary>Chooses the runs to start, in their order.</summary>
    /// <param name="launched">The runs that use cores already.</param>
    /// <param name="waiting">The runs to choose from.</param>
    /// <param name="capacity">What all runs together can use.</param>
    /// <param name="programsPerProject">How many programs of each project can exist at once.</param>
    public static IReadOnlyList<StoredRun> Choose(IReadOnlyList<StoredRun> launched, IReadOnlyList<StoredRun> waiting, Capacity capacity, int programsPerProject)
    {
        var usedCores = launched.Sum(run => run.Cores);
        var usedMemory = launched.Sum(run => (double)run.MemoryMegabytes);
        var projects = waiting.GroupBy(run => run.Project)
            .Select(group => new ProjectShare([.. launched.Where(run => run.Project == group.Key)], [.. group]))
            .ToList();
        var chosen = new List<StoredRun>();
        while (projects.Where(project => project.Waiting.Count > 0 && project.Programs < programsPerProject)
                   .MinBy(project => (project.Cores, project.Waiting.Min(run => run.Id))) is ProjectShare next)
        {
            var run = next.Next();
            // Only its own project keeps the run waiting, so an empty place for it would not help.
            if (next.Programs > 0 && !Fits(run, next.Cores, next.Memory, capacity))
            {
                projects.Remove(next);
                continue;
            }

            // Stops at the first run that does not fit, so that small runs cannot keep a large one waiting forever.
            // A run that needs more than there is starts when it is alone.
            var isAlone = launched.Count + chosen.Count == 0;
            if (!isAlone && !Fits(run, usedCores, usedMemory, capacity))
                break;
            usedCores += run.Cores;
            usedMemory += run.MemoryMegabytes;
            next.Take(run);
            chosen.Add(run);
        }
        return chosen;
    }

    private static bool Fits(StoredRun run, double usedCores, double usedMemory, Capacity capacity)
    {
        return usedCores + run.Cores <= capacity.Cores && usedMemory + run.MemoryMegabytes <= capacity.MemoryMegabytes;
    }

    private sealed class ProjectShare(List<StoredRun> launched, List<StoredRun> waiting)
    {
        private readonly Dictionary<string, double> coresOfUsers = launched.GroupBy(run => run.Owner).ToDictionary(user => user.Key, user => user.Sum(run => run.Cores));

        public List<StoredRun> Waiting { get; } = waiting;

        public double Cores { get; private set; } = launched.Sum(run => run.Cores);

        public double Memory { get; private set; } = launched.Sum(run => (double)run.MemoryMegabytes);

        public int Programs { get; private set; } = launched.Count;

        public StoredRun Next() => Waiting.MinBy(run => (-(int)run.Priority, coresOfUsers.GetValueOrDefault(run.Owner), run.Id))!;

        public void Take(StoredRun run)
        {
            Waiting.Remove(run);
            Cores += run.Cores;
            Memory += run.MemoryMegabytes;
            Programs++;
            coresOfUsers[run.Owner] = coresOfUsers.GetValueOrDefault(run.Owner) + run.Cores;
        }
    }
}
