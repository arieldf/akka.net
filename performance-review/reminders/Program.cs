#nullable enable

using System.Collections.Concurrent;
using System.Reflection;
using Akka.Reminders;
using Akka.Reminders.Storage;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

BenchmarkRunner.Run<ReminderOverviewBenchmarks>();

[MemoryDiagnoser, InProcess, WarmupCount(3), IterationCount(7)]
public class ReminderOverviewBenchmarks
{
    private readonly InMemoryReminderStorage _storage = new();
    private readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;
    private ConcurrentDictionary<(ReminderEntity, ReminderKey, DateTimeOffset), ScheduledReminder> _pending = null!;

    [Params(10, 1000, 25000)]
    public int Pending { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        var random = new Random(3842);
        var reminders = Enumerable.Range(0, Pending).Select(i => new ScheduledReminder(
            new ReminderEntity("region", i.ToString()), new ReminderKey("wake up"),
            _now.AddSeconds(random.Next(-600, 86400)), "payload",
            RepeatInterval: i % 3 == 0 ? TimeSpan.FromHours(1) : null,
            DeliveryDeadlineUtc: i % 4 == 0 ? _now : null));
        await _storage.UpsertReminderOccurrencesAsync(reminders);
        var field = typeof(InMemoryReminderStorage).GetField("_pendingReminders",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        _pending = (ConcurrentDictionary<(ReminderEntity, ReminderKey, DateTimeOffset), ScheduledReminder>)field.GetValue(_storage)!;
        if (await Current() != await CountAndMinimum())
            throw new InvalidOperationException("Count or due time differed.");
    }

    [Benchmark(Baseline = true)]
    public Task<ReminderOverview> Current() => _storage.GetRemindersOverviewAsync(_now);

    [Benchmark]
    public Task<ReminderOverview> CountAndMinimum()
    {
        long count = 0;
        var earliest = DateTimeOffset.MaxValue;
        // Preserve the storage method's Values snapshot and its active-pending rule.
        foreach (var reminder in _pending.Values)
        {
            if (!reminder.RepeatInterval.HasValue && reminder.Deadline.IsExpired(_now))
                continue;
            count++;
            if (reminder.When < earliest)
                earliest = reminder.When;
        }

        return Task.FromResult(count == 0 ? ReminderOverview.Empty : new ReminderOverview
        {
            TotalPendingReminders = count,
            TimeUntilNext = earliest - _now
        });
    }
}
