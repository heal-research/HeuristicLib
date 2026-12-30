using System.Text.Json;

namespace HEAL.HeuristicLib.Tests.Benchmarks;

// Judges invented measurements, so the results do not depend on the machine.
public class ComparisonTests
{
    private readonly List<Call> calls = [];

    [Fact]
    public void UnchangedWorkload_IsWithinAndMeasuredOnce()
    {
        var (result, _) = Single(call => Measured(call, 1.0));

        (result.Verdict, result.Pass).ShouldBe((Verdict.Within, 1));
        calls.Count.ShouldBe(2 * 5);
    }

    [Fact]
    public void SlowerWorkload_IsMeasuredAgainWithMoreRounds()
    {
        var (result, _) = Single(call => Measured(call, 1.25));

        (result.Verdict, result.Pass).ShouldBe((Verdict.Slower, 2));
        result.Ratio.Estimate.ShouldBe(1.25, 1e-9);
        calls.Count(call => call.Pass == 1).ShouldBe(2 * 5);
        calls.Count(call => call.Pass == 2).ShouldBe(2 * 10);
    }

    [Fact]
    public void FasterWorkload_IsMeasuredOnce()
    {
        var (result, _) = Single(call => Measured(call, 0.75));

        (result.Verdict, result.Pass).ShouldBe((Verdict.Faster, 1));
        calls.Count.ShouldBe(2 * 5);
    }

    [Theory]
    [InlineData(1.0, Verdict.Within)]
    [InlineData(0.75, Verdict.Faster)]
    public void SecondMeasurement_DecidesAlone(double second, Verdict expected)
    {
        var (result, _) = Single(call => Measured(call, call.Pass == 1 ? 1.25 : second));

        (result.Verdict, result.Pass).ShouldBe((expected, 2));
        result.Ratio.Estimate.ShouldBe(second, 1e-9);
    }

    [Fact]
    public void UnclearWorkload_IsMeasuredAgainAndCanStayUnclear()
    {
        // Each version takes either 100 or 200.
        var (result, _) = Single(call => Measured(call, 1.0) with { Nanoseconds = call.Round % 2 == 0 ? 100 : 200 });

        (result.Verdict, result.Pass).ShouldBe((Verdict.Inconclusive, 2));
    }

    [Fact]
    public void OnlyWorkloadsThatNeedIt_AreMeasuredAgain()
    {
        var (results, _) = Run(["same", "slow"], call => Measured(call, call.Workload == "slow" ? 1.25 : 1.0));

        results.Select(result => (result.Workload, result.Verdict, result.Pass))
            .ShouldBe([("same", Verdict.Within, 1), ("slow", Verdict.Slower, 2)]);
        calls.Where(call => call.Pass == 2).ShouldAllBe(call => call.Workload == "slow");
    }

    // A slowdown of 7% lies between the two thresholds.
    [Theory]
    [InlineData(0.05, Verdict.Slower)]
    [InlineData(0.10, Verdict.Within)]
    public void Threshold_DecidesWhichSlowdownCounts(double threshold, Verdict expected)
    {
        Single(call => Measured(call, 1.07), threshold).Result.Verdict.ShouldBe(expected);
    }

    [Fact]
    public void Versions_AreMeasuredInTurnAndTheFirstAlternates()
    {
        Run(["a", "b"], call => Measured(call, 1.0));

        calls.Take(8).Select(call => $"{call.Workload} {call.Build}").ShouldBe(
            ["a candidate", "a base", "b base", "b candidate", "a base", "a candidate", "b candidate", "b base"]);
    }

    [Fact]
    public void SkippedWork_IsNotReportedAsASpeedup()
    {
        // Twice as fast, because it computes something else.
        var (result, _) = Single(call => Measured(call, 0.5) with { Results = Digest(call.Build) });

        (result.Verdict, result.Agreement, result.Pass).ShouldBe((Verdict.DifferentResults, Agreement.Different, 1));
    }

    [Fact]
    public void DifferentWorkInTheSecondMeasurement_IsNoticed()
    {
        Single(call => Measured(call, 1.25) with { Results = Digest(call is { Build: "candidate", Pass: 2 } ? "odd" : "usual") })
            .Result.Verdict.ShouldBe(Verdict.DifferentResults);
    }

    [Fact]
    public void ResultsThatDifferByRounding_AreJudged()
    {
        var (result, _) = Single(call => Measured(call, 0.5) with { Results = new ResultDigest(call.Build, "same") });

        (result.Verdict, result.Agreement).ShouldBe((Verdict.Faster, Agreement.Rounding));
    }

    // Every candidate process must allocate at least eight bytes more than every process of the base.
    [Theory]
    [InlineData(100, 108, true)]
    [InlineData(100, 107, false)]
    [InlineData(100, 92, false)]
    public void Allocations_CountAsMoreBeyondRounding(long baseline, long candidate, bool expected)
    {
        var (result, _) = Single(call => Measured(call, 1.0) with { Bytes = call.Build == "base" ? baseline : candidate });

        result.AllocatesMore.ShouldBe(expected);
        (result.Verdict, result.BaseBytes, result.CandidateBytes).ShouldBe((Verdict.Within, baseline, candidate));
    }

    [Fact]
    public void Allocations_ThatOverlapAreNotMore()
    {
        var (result, _) = Single(call => Measured(call, 1.0) with
        {
            Bytes = call switch { { Build: "candidate" } => 150, { Round: 1 } => 200, _ => 100 }
        });

        (result.BaseBytes, result.CandidateBytes, result.AllocatesMore).ShouldBe((100, 150, false));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void FailedWorkload_IsNamedAndTheOthersContinue(int pass, int round)
    {
        var (results, comparison) = Run(["broken", "fine"], call =>
        {
            if (call == new Call("base", "broken", pass, round))
                throw new MeasurementException("it crashed");
            return Measured(call, call.Workload == "broken" ? 1.25 : 1.0);
        });

        results.Select(result => result.Workload).ShouldBe(["fine"]);
        comparison.Failures.ShouldBe(new Dictionary<string, string> { ["broken"] = "base: it crashed" });
        calls.ShouldNotContain(call => call.Workload == "broken" && call.Pass == pass && call.Round > round);
    }

    [Fact]
    public void OtherExceptions_EndTheComparison()
    {
        Should.Throw<OperationCanceledException>(() => Run(["a"], _ => throw new OperationCanceledException()));
    }

    [Fact]
    public void EveryMeasurement_IsWrittenAsALine()
    {
        var lines = new StringWriter();

        Create(call => Measured(call, 1.25), lines).Run(["a"], threshold: 0.1);

        var written = lines.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonSerializer.Deserialize<Sample>(line)!);
        written.Select(sample => new Call(sample.Build, sample.Workload, sample.Pass, sample.Round)).ShouldBe(calls);
    }

    [Fact]
    public void Check_ListsDifferentResultsAndFailuresSeparately()
    {
        var comparison = Create(call => call switch
        {
            { Workload: "broken", Build: "candidate" } => throw new MeasurementException("it crashed"),
            { Workload: "different" } => Measured(call, 1.0) with { Results = Digest(call.Build) },
            { Workload: "rounding" } => Measured(call, 1.0) with { Results = new ResultDigest(call.Build, "same") },
            _ => Measured(call, 1.0)
        }, TextWriter.Null);

        comparison.Check(["same", "broken", "different", "rounding"], CancellationToken.None).ShouldBe(["different"]);

        comparison.Failures.Keys.ShouldBe(["broken"]);
        calls.Count(call => call.Workload != "broken").ShouldBe(6);
    }

    [Fact]
    public void Check_StopsWithoutAFailure()
    {
        using var stop = new CancellationTokenSource();
        var comparison = Create(_ =>
        {
            stop.Cancel();
            throw new OperationCanceledException(stop.Token);
        }, TextWriter.Null);

        Should.Throw<OperationCanceledException>(() => comparison.Check(["a", "b"], stop.Token));

        comparison.Failures.ShouldBeEmpty();
    }

    private (Result Result, Comparison Comparison) Single(Func<Call, Measurement> measure, double threshold = 0.1)
    {
        var (results, comparison) = Run(["workload"], measure, threshold);
        return (results.ShouldHaveSingleItem(), comparison);
    }

    private (IReadOnlyList<Result> Results, Comparison Comparison) Run(
        string[] workloads, Func<Call, Measurement> measure, double threshold = 0.1)
    {
        var comparison = Create(measure, TextWriter.Null);
        return (comparison.Run(workloads, threshold), comparison);
    }

    private Comparison Create(Func<Call, Measurement> measure, TextWriter lines)
    {
        Build[] builds = [new("base", "base.dll", "a"), new("candidate", "candidate.dll", "b")];
        return new Comparison(builds, (build, workload) =>
        {
            Call call;
            lock (calls)
            {
                // The first measurement has five rounds.
                var earlier = calls.Count(other => other.Build == build.Name && other.Workload == workload);
                call = new Call(build.Name, workload, earlier < 5 ? 1 : 2, earlier < 5 ? earlier + 1 : earlier - 4);
                calls.Add(call);
            }
            return measure(call);
        }, lines);
    }

    // 100 ns in the base and the factor of it in the candidate. The rounds spread by 1%, as real processes do.
    private static Measurement Measured(Call call, double factor)
    {
        return new Measurement(100 * (1 + (0.001 * call.Round)) * (call.Build == "candidate" ? factor : 1), 100, Digest("same"));
    }

    private static ResultDigest Digest(string text)
    {
        return new ResultDigest(text, text);
    }

    private sealed record Call(string Build, string Workload, int Pass, int Round);
}
