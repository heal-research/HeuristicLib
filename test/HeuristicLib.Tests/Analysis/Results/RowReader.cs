namespace HEAL.HeuristicLib.Tests.Analysis;

/// <summary>A reader that has only its cursor and the rows it has received, as a program outside the process does.</summary>
internal sealed class RowReader<TRow>(IRowSource<TRow> source)
{
    private readonly List<TRow> rows = [];
    private ResultCursor cursor;

    public IReadOnlyList<TRow> Rows => rows;

    /// <summary>Reads once and returns how many rows the source sent.</summary>
    /// <param name="applied">How many of them the reader takes, which leaves it with the first rows of the state. By default all.</param>
    public int Read(int applied = int.MaxValue)
    {
        var slice = source.Read(cursor);
        slice.Keep.ShouldBeInRange(0, rows.Count);
        rows.RemoveRange(slice.Keep, rows.Count - slice.Keep);
        rows.AddRange(slice.Rows.Take(applied));
        cursor = new(rows.Count, slice.Version);
        return slice.Rows.Count;
    }
}

internal static class RowSourceChecks
{
    /// <summary>
    /// Lets several readers read at random moments of a random history. Each must have the present rows after every complete read,
    /// also if an earlier read gave it only the first rows of a state.
    /// </summary>
    public static void CheckRandomHistories<TRow>(IRowSource<TRow> source, Action<System.Random> change, Func<IEnumerable<TRow>> present,
        int seed, Func<TRow, object>? comparable = null)
    {
        var random = new System.Random(seed);
        var compared = comparable ?? (row => row!);
        CheckACursorBeyondTheRows(source);
        var readers = Enumerable.Range(0, 4).Select(_ => new RowReader<TRow>(source)).ToArray();
        for (var step = 0; step < 80; step++)
        {
            change(random);
            CheckACursorBeyondTheRows(source);
            foreach (var reader in readers.Where(_ => random.Next(4) == 0))
            {
                var expected = present().Select(compared).ToArray();
                if (random.Next(3) == 0)
                {
                    reader.Read(applied: random.Next(4));
                    reader.Rows.Select(compared).ShouldBe(expected.Take(reader.Rows.Count));
                    continue;
                }
                reader.Read();
                reader.Rows.Select(compared).ShouldBe(expected);
                reader.Read().ShouldBe(0);
            }
        }
    }

    /// <summary>
    /// A program can send any numbers. A cursor with more rows than there are or with a newer version gets everything.
    /// </summary>
    public static void CheckACursorBeyondTheRows<TRow>(IRowSource<TRow> source)
    {
        var present = source.Read(default);
        var (count, version) = (present.Rows.Count, present.Version);
        ResultCursor[] beyond =
        [
            new(count + 1, 0), new(count + 1, Math.Max(0, version - 1)), new(count + 1, version), new(int.MaxValue, version),
            new(1, version + 1), new(count, version + 1), new(count + 1, version + 1), new(count, long.MaxValue)
        ];

        foreach (var cursor in beyond)
        {
            var slice = source.Read(cursor);
            (slice.Keep, slice.Version, slice.Rows).ShouldBe((0, version, present.Rows), $"{cursor} at version {version}");
        }
    }

    /// <summary>
    /// Lets readers follow a source while another thread changes it all the time. A source that reads outside its lock gives a torn
    /// state or throws.
    /// </summary>
    public static async Task CheckConcurrentReads<TRow>(IRowSource<TRow> source, Action<int> change, Action<IReadOnlyList<TRow>> check)
    {
        CheckACursorBeyondTheRows(source);
        using var start = new Barrier(3);
        var writer = InThread(() =>
        {
            start.SignalAndWait();
            for (var step = 0; step < 20_000; step++)
                change(step);
        });
        var readers = Enumerable.Range(0, 2).Select(_ => new RowReader<TRow>(source)).ToArray();
        var reading = readers.Select(reader => InThread(() =>
        {
            start.SignalAndWait();
            while (!writer.IsCompleted)
            {
                if (reader.Read() > 0)
                    check(reader.Rows);
            }
            reader.Read();
        })).ToArray();
        await Task.WhenAll([writer, .. reading]);

        CheckACursorBeyondTheRows(source);
        var complete = new RowReader<TRow>(source);
        complete.Read().ShouldBeGreaterThan(0);
        foreach (var reader in readers)
            reader.Rows.ShouldBe(complete.Rows);

        static Task InThread(Action action) =>
            Task.Factory.StartNew(action, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
}
