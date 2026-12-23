using HEAL.HeuristicLib.Server;

namespace HEAL.HeuristicLib.Tests.Server;

// Several people share the cores of a server.
public sealed class StartOrderScenarios
{
    private const int ManyPrograms = 100;

    private int created;

    [Fact]
    public void ProjectsShareTheCoresAndUsersShareThoseOfTheirProject()
    {
        List<StoredRun> waiting =
        [
            .. Runs(6, "vision", "ada"),
            .. Runs(2, "vision", "ben"),
            .. Runs(3, "scheduling", "eva")
        ];

        // Eva is alone in her project and gets as much as Ada and Ben together.
        Order([], waiting, cores: 6).ShouldBe(["ada", "eva", "ben", "eva", "ada", "eva"]);
    }

    [Fact]
    public void WhatRunsAlreadyCounts()
    {
        var launched = Runs(3, "vision", "ada");
        List<StoredRun> waiting = [.. Runs(3, "vision", "ada"), .. Runs(2, "vision", "ben"), .. Runs(1, "scheduling", "eva")];

        Order(launched, waiting, cores: 6).ShouldBe(["eva", "ben", "ben"]);
    }

    [Fact]
    public void ThePriorityOnlyCountsWithinAProject()
    {
        List<StoredRun> waiting =
        [
            .. Runs(2, "vision", "ada"),
            .. Runs(2, "vision", "ben", RunPriority.High),
            .. Runs(2, "scheduling", "eva", RunPriority.Low)
        ];

        Order([], waiting, cores: 5).ShouldBe(["ben", "eva", "ben", "eva", "ada"]);
    }

    [Fact]
    public void ALargeRunWaitsForItsPlaceAndSmallOnesDoNotOvertakeIt()
    {
        List<StoredRun> waiting = [.. Runs(1, "vision", "ada", cores: 4), .. Runs(3, "vision", "ben")];

        Order(Runs(1, "vision", "cem"), waiting, cores: 4).ShouldBeEmpty();
        Order([], waiting, cores: 4).ShouldBe(["ada"]);
    }

    [Fact]
    public void AProjectThatWaitsForItselfDoesNotStopTheOthers()
    {
        List<StoredRun> waiting = [.. Runs(1, "vision", "ada", cores: 4), .. Runs(5, "scheduling", "eva")];

        // Ada's large run cannot start before her small one ends, whatever the others do.
        Order(Runs(1, "vision", "ada"), waiting, cores: 4).ShouldBe(["eva", "eva", "eva"]);
    }

    [Fact]
    public void ARunThatNeedsMoreThanAllCoresStartsAlone()
    {
        List<StoredRun> waiting = [.. Runs(1, "vision", "ada", cores: 8), .. Runs(1, "vision", "ben")];

        Order([], waiting, cores: 4).ShouldBe(["ada"]);
    }

    [Fact]
    public void AProjectCannotFloodThePlatform()
    {
        List<StoredRun> waiting = [.. Runs(5, "vision", "ada"), .. Runs(1, "scheduling", "eva")];

        StartOrder.Choose([], waiting, Capacity.Unlimited, programsPerProject: 2).Select(run => run.Owner).ShouldBe(["ada", "eva", "ada"]);
    }

    [Fact]
    public void ManySmallRunsDoNotNeedMoreMemoryThanThereIs()
    {
        List<StoredRun> waiting = [.. Runs(5, "vision", "ada", cores: 0.1)];

        // Each run needs 1000 MB.
        StartOrder.Choose(Runs(1, "vision", "ben"), waiting, new Capacity(Cores: 8, MemoryMegabytes: 3500), ManyPrograms).Count.ShouldBe(2);
        StartOrder.Choose([], waiting, new Capacity(Cores: 8, MemoryMegabytes: 500), ManyPrograms).Count.ShouldBe(1);
    }

    private static IEnumerable<string> Order(IReadOnlyList<StoredRun> launched, IReadOnlyList<StoredRun> waiting, double cores)
    {
        return StartOrder.Choose(launched, waiting, new Capacity(cores, double.PositiveInfinity), ManyPrograms).Select(run => run.Owner);
    }

    // Each run is younger than those before it.
    private List<StoredRun> Runs(int count, string project, string owner, RunPriority priority = RunPriority.Normal, double cores = 1)
    {
        return [.. Enumerable.Range(0, count).Select(_ => new StoredRun
        {
            Id = Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddMilliseconds(++created)),
            Owner = owner,
            Project = project,
            Priority = priority,
            Cores = cores,
            MemoryMegabytes = 1000,
            ImageId = "",
            Problem = "",
            ConfigurationHash = ""
        })];
    }
}
