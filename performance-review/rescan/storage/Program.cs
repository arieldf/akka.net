#nullable enable
using System.Diagnostics;
using System.Globalization;
using Akka.Persistence.Query.InMemory;
using Akka.Reminders.Sqlite.Internal;
using Microsoft.Data.Sqlite;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
bool measure = args.Contains("--measure");
Console.WriteLine("workload,variant,round,microseconds,bytes");
foreach (var width in new[] { 1, 100, 500 })
{
    var page = Enumerable.Range(0, width).Select(i => new Sample(i)).ToArray();
    foreach (bool baseline in new[] { true, false })
        ExerciseBuffer(baseline, page, 1, verifyFailure: true);
    int repetitions = Math.Max(8, 4096 / width);
    Compare($"buffer-fill-drain-one-{width}", b => ExerciseBuffer(b, page, repetitions), repetitions);
}

foreach (int rows in new[] { 10, 1000 })
{
    foreach (int bytes in new[] { 128, 4096 })
    {
        using var fixture = new CancelFixture(rows, bytes);
        fixture.Verify();
        Compare($"cancel-keys-{rows}x{bytes}", b => fixture.Cancel(b, update: false), 1);
        Compare($"cancel-with-update-{rows}x{bytes}", b => fixture.Cancel(b, update: true), 1);
    }
}

void Compare(string name, Action<bool> action, int units)
{
    if (!measure) return;
    for (int round = 0; round <= 9; round++)
    {
        foreach (bool baseline in round % 2 == 0 ? new[] { true, false } : new[] { false, true })
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            action(baseline);
            double microseconds = Stopwatch.GetElapsedTime(start).TotalMicroseconds / units;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            if (round > 0)
                Console.WriteLine($"{name},{(baseline ? "current" : "candidate")},{round},{microseconds:F3},{(double)allocated / units:F1}");
        }
    }
}

static void ExerciseBuffer(bool baseline, Sample[] page, int repetitions, bool verifyFailure = false)
{
    int next = 0;
    bool interrupt = verifyFailure;
    void OnNext(Sample item)
    {
        if (item.Ordinal != next) throw new InvalidOperationException("FIFO order changed.");
        next++;
        if (interrupt && next == Math.Min(2, page.Length)) throw new OperationCanceledException();
    }

    var current = new DeliveryBuffer<Sample>(OnNext);
    var candidate = new QueuedBuffer<Sample>(OnNext);
    Action<Sample> add = baseline ? current.Add : candidate.Add;
    Action<IEnumerable<Sample>> addRange = baseline ? current.AddRange : candidate.AddRange;
    Action<long> deliver = baseline ? current.DeliverBuffer : candidate.Deliver;
    Func<int> length = baseline ? () => current.Length : () => candidate.Count;

    // After a callback failure the existing actor buffer still owns the entire range.
    if (verifyFailure)
    {
        addRange(page);
        try { deliver(long.MaxValue); throw new InvalidOperationException("Missing callback error."); }
        catch (OperationCanceledException) { }
        if (length() != page.Length) throw new InvalidOperationException("Partial drain after callback error.");
        interrupt = false;
        next = 0;
        deliver(-1);
        deliver(long.MaxValue);
        if (next != page.Length || length() != 0) throw new InvalidOperationException("Incomplete unbounded delivery.");
    }

    for (int cycle = 0; cycle < repetitions; cycle++)
    {
        next = 0;
        foreach (var item in page) add(item);
        deliver(0);
        for (int i = 0; i < page.Length; i++) deliver(1);
        if (next != page.Length || length() != 0) throw new InvalidOperationException("Incomplete page.");
    }
}

internal sealed record Sample(int Ordinal);

internal sealed class QueuedBuffer<T>(Action<T> onNext)
{
    private readonly Queue<T> _queue = new();
    public int Count => _queue.Count;
    public void Add(T item) => _queue.Enqueue(item);
    public void AddRange(IEnumerable<T> items)
    {
        // Enumerate before changing queue state, as ImmutableArray.AddRange does.
        foreach (var item in items.ToArray()) _queue.Enqueue(item);
    }

    public void Deliver(long demand)
    {
        if (demand <= 0 || _queue.Count == 0) return;
        int count = (int)Math.Min(demand, _queue.Count);
        if (count == 1) onNext(_queue.Peek());
        else
        {
            int sent = 0;
            foreach (var item in _queue)
            {
                onNext(item);
                if (++sent == count) break;
            }
        }
        for (int i = 0; i < count; i++) _queue.Dequeue();
    }
}

internal sealed class CancelFixture : IDisposable
{
    private static readonly SqliteDialect Dialect = SqliteDialect.Instance;
    private const string Table = "scheduled_reminders";
    private readonly SqliteConnection _db = new("Data Source=:memory:");
    private readonly string _wide = Dialect.GetFetchRemindersSql(Table);
    private readonly string _narrow;
    private readonly string _update = Dialect.GetCancelAllRemindersSql(Table);
    private readonly int _rows;

    public CancelFixture(int rows, int bytes)
    {
        _rows = rows;
        _narrow = "SELECT reminder_key " + _wide[_wide.IndexOf("FROM ", StringComparison.Ordinal)..];
        _db.Open();
        using var cmd = _db.CreateCommand();
        cmd.CommandText = Dialect.GetCreateTableSql(Table);
        cmd.ExecuteNonQuery();
        cmd.CommandText = """
            INSERT INTO scheduled_reminders (shard_region_name,entity_id,reminder_key,when_utc,due_time_utc,
                repeat_interval_ticks,serializer_id,manifest,payload,delivery_deadline_utc,is_completed,completion_status)
            VALUES('s',@entity,@key,@when,@due,@interval,-999,'unreadable',zeroblob(@size),@deadline,@done,@status)
            """;
        foreach (string key in new[] { "entity", "key", "when", "due", "interval", "size", "deadline", "done", "status" })
            cmd.Parameters.AddWithValue("@" + key, DBNull.Value);
        using var setup = _db.BeginTransaction();
        cmd.Transaction = setup;
        for (int i = 0; i <= rows; i++)
        {
            cmd.Parameters["@entity"].Value = i == rows ? "other" : "entity";
            cmd.Parameters["@key"].Value = "key-" + i % Math.Max(2, rows / 4);
            cmd.Parameters["@when"].Value = (37 * i % rows).ToString("D9");
            cmd.Parameters["@due"].Value = i.ToString("D9");
            cmd.Parameters["@size"].Value = bytes;
            cmd.Parameters["@done"].Value = i % 7 == 4 ? 1 : 0;
            cmd.Parameters["@status"].Value = i % 7 == 5 ? "AwaitingAck" : "Pending";
            cmd.Parameters["@interval"].Value = i % 7 == 3 ? 1 : DBNull.Value;
            cmd.Parameters["@deadline"].Value = i % 7 is 2 or 3 or 5 ? "2000" : DBNull.Value;
            cmd.ExecuteNonQuery();
        }
        setup.Commit();
    }

    public void Verify()
    {
        var baseline = Cancel(true, true);
        var candidate = Cancel(false, true);
        if (baseline.Changed != candidate.Changed || !baseline.Keys.SequenceEqual(candidate.Keys)
            || baseline.Keys.Count == 0 || baseline.Changed != _rows - (_rows + 2) / 7)
            throw new InvalidOperationException("Cancel changed response keys or affected occurrences.");
        if (Cancel(false, true, "absent").Changed != 0)
            throw new InvalidOperationException("Empty entity should skip the update.");
    }

    public (List<string> Keys, int Changed) Cancel(bool baseline, bool update, string entity = "entity")
    {
        using var transaction = _db.BeginTransaction();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        using (var query = _db.CreateCommand())
        {
            query.Transaction = transaction;
            query.CommandText = baseline ? _wide : _narrow;
            query.Parameters.AddWithValue("@EntityId", entity);
            query.Parameters.AddWithValue("@ShardRegionName", "s");
            query.Parameters.AddWithValue("@Now", "2025");
            using var reader = query.ExecuteReader();
            while (reader.Read()) keys.Add(reader.GetString(reader.GetOrdinal("reminder_key")));
        }
        int changed = 0;
        if (update && keys.Count > 0)
        {
            using var cmd = _db.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = _update;
            cmd.Parameters.AddWithValue("@EntityId", entity);
            cmd.Parameters.AddWithValue("@ShardRegionName", "s");
            cmd.Parameters.AddWithValue("@CompletedAtUtc", "2025");
            changed = cmd.ExecuteNonQuery();
        }
        transaction.Rollback();
        return (keys.ToList(), changed);
    }

    public void Dispose() => _db.Dispose();
}
