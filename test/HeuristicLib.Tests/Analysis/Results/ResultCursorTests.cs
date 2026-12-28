namespace HEAL.HeuristicLib.Tests.Analysis;

public sealed class ResultCursorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NoTextIsTheBeginning(string? text)
    {
        ResultCursor.TryParse(text, out var cursor).ShouldBeTrue();

        cursor.ShouldBe(default);
    }

    [Fact]
    public void TheTextKeepsEveryPart()
    {
        var cursor = new ResultCursor(int.MaxValue, long.MaxValue) { Table = long.MaxValue };

        ResultCursor.TryParse(cursor.ToString(), out var parsed).ShouldBeTrue();

        parsed.ShouldBe(cursor);
        parsed.ShouldNotBe(new ResultCursor(int.MaxValue, long.MaxValue));
    }

    // Such a cursor would have a text that cannot be read, and a source would return a negative number of rows to keep.
    [Fact]
    public void NegativeNumbersAreRejected()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new ResultCursor(-1, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => new ResultCursor(0, -1));
        Should.Throw<ArgumentOutOfRangeException>(() => default(ResultCursor) with { Rows = -1 });
        Should.Throw<ArgumentOutOfRangeException>(() => default(ResultCursor) with { Version = -1 });
    }

    // The text comes from another program.
    [Fact]
    public void ALongTextIsRejectedWithoutSplittingIt()
    {
        var text = new string('.', 100_000);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var parsed = ResultCursor.TryParse(text, out _);

        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBeLessThan(10_000);
        parsed.ShouldBeFalse();
    }

    // Another number of parts, a part that is no number, a sign, a space, and one above the range of each part.
    [Theory]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("1..3")]
    [InlineData("1.x.3")]
    [InlineData("1.-2.3")]
    [InlineData("1. 2.3")]
    [InlineData("9223372036854775808.2.3")]
    [InlineData("1.2147483648.3")]
    [InlineData("1.2.9223372036854775808")]
    public void AnotherTextIsNoCursor(string text)
    {
        ResultCursor.TryParse(text, out _).ShouldBeFalse();
    }
}
