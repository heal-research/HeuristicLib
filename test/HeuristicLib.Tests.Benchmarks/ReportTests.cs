namespace HEAL.HeuristicLib.Tests.Benchmarks;

public class ReportTests
{
    [Fact]
    public void Write_DescribesEveryResultInWords()
    {
        var text = Write([
            Row("within", 1.0, 0.98, 1.02, Verdict.Within),
            Row("a little slower", 1.05, 1.03, 1.07, Verdict.Within),
            Row("a little faster", 0.95, 0.93, 0.97, Verdict.Within) with { CandidateBytes = 90 },
            Row("slower", 1.3, 1.2, 1.4, Verdict.Slower) with { Pass = 2, AllocatesMore = true, CandidateBytes = 120 },
            Row("faster", 0.5, 0.4, 0.6, Verdict.Faster) with { Agreement = Agreement.Rounding },
            Row("faster again", 0.6, 0.5, 0.7, Verdict.Faster) with { Pass = 2 },
            Row("unclear", 1.1, 0.9, 1.3, Verdict.Inconclusive) with { Pass = 2 },
            Row("skips", 0.5, 0.4, 0.6, Verdict.DifferentResults) with { Agreement = Agreement.Different }
        ]);

        text.ShouldContain("1 different results, 1 slower, 1 inconclusive, 2 faster, 3 within 10%. 1 allocate more.");
        text.Split('\n').Where(line => line.StartsWith("| ", StringComparison.Ordinal)).Skip(2).ShouldBe([
            "| skips | 100.0 ns | 50.0 ns | 0.500 (0.400 to 0.600) | 100 | **different results** |",
            "| slower | 100.0 ns | 130.0 ns | 1.300 (1.200 to 1.400) | 100 to 120 **more** | **slower**, measured again |",
            "| unclear | 100.0 ns | 110.0 ns | 1.100 (0.900 to 1.300) | 100 | **inconclusive**, measured again |",
            "| faster again | 100.0 ns | 60.0 ns | 0.600 (0.500 to 0.700) | 100 | **faster**, measured again |",
            "| faster | 100.0 ns | 50.0 ns | 0.500 (0.400 to 0.600) | 100 | **faster**, results differ by rounding, not confirmed |",
            "| a little slower | 100.0 ns | 105.0 ns | 1.050 (1.030 to 1.070) | 100 | within 10% |",
            "| within | 100.0 ns | 100.0 ns | 1.000 (0.980 to 1.020) | 100 | within 10% |",
            "| a little faster | 100.0 ns | 95.0 ns | 0.950 (0.930 to 0.970) | 100 to 90 | within 10% |"
        ]);
    }

    [Fact]
    public void Write_WithoutResultsNamesTheVersionsTheCoresAndTheFailures()
    {
        var text = Write([], measure: (_, workload) =>
        {
            if (workload == "broken")
                throw new MeasurementException("it crashed\nat a line");
            return new Measurement(1, 1, new ResultDigest("e", "r"));
        });

        text.ShouldContain("`compare --base main`");
        text.ShouldContain("- Base 123456789, candidate abcdef123 with uncommitted changes\n");
        text.ShouldContain(", all cores, ");
        text.ShouldContain("- **broken failed** in the ");
        text.ShouldEndWith(": it crashed\n");
    }

    [Theory]
    [InlineData(999, "999.0 ns")]
    [InlineData(1_000, "1.0 µs")]
    [InlineData(999_000, "999.0 µs")]
    [InlineData(1_000_000, "1.00 ms")]
    public void Write_ChoosesTheUnitOfATime(double nanoseconds, string expected)
    {
        Write([Row("workload", 1.0, 0.98, 1.02, Verdict.Within) with { BaseNanoseconds = nanoseconds }])
            .ShouldContain($"| {expected} | 100.0 ns |");
    }

    private static string Write(Result[] results, Measure? measure = null)
    {
        var baseline = new Build("base", "base.dll", "123456789");
        var candidate = new Build("candidate", "candidate.dll", "abcdef123 with uncommitted changes");
        var comparison = new Comparison(
            [baseline, candidate], measure ?? ((_, _) => new Measurement(1, 1, new ResultDigest("", ""))), TextWriter.Null);
        comparison.Check(["fine", "broken"], CancellationToken.None);
        return Report.Write(new Options(["compare", "--base", "main"]), baseline, candidate, comparison, results);
    }

    private static Result Row(string workload, double estimate, double low, double high, Verdict verdict)
    {
        return new Result(
            workload, 100, 100 * estimate, new Ratio(estimate, low, high), BaseBytes: 100, CandidateBytes: 100, AllocatesMore: false,
            Agreement.Same, verdict, Pass: 1);
    }
}
