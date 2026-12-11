#nullable enable

using Akka.Reminders.Storage;
using BenchmarkDotNet.Attributes;

namespace Akka.Reminders.Benchmarks;

[MemoryDiagnoser]
public class InMemoryReminderOverviewBenchmarks
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private readonly InMemoryReminderStorage _storage = new();

    [Params(0, 10, 1_000, 25_000)]
    public int ReminderCount { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        var random = new Random(3842);
        var reminders = new ScheduledReminder[ReminderCount];
        var activeTimes = new List<DateTimeOffset>();
        var key = new ReminderKey("wake up");
        for (var i = 0; i < ReminderCount; i++)
        {
            var recurring = i % 3 == 0;
            var expired = i % 4 == 0;
            var seconds = expired ? -random.Next(60, 3600) : random.Next(-600, 86400);
            var when = Now.AddSeconds(seconds);
            reminders[i] = new ScheduledReminder(
                new ReminderEntity("region", $"entity-{i}"), key, when, "payload",
                RepeatInterval: recurring ? TimeSpan.FromHours(1) : null,
                DeliveryDeadlineUtc: expired ? Now : null);
            if (recurring || !expired)
                activeTimes.Add(when);
        }

        await _storage.UpsertReminderOccurrencesAsync(reminders);
        var expectedDelay = activeTimes.Count == 0 ? TimeSpan.MaxValue : activeTimes.Min() - Now;
        var overview = await _storage.GetRemindersOverviewAsync(Now);
        if (overview.TotalPendingReminders != activeTimes.Count || overview.TimeUntilNext != expectedDelay)
            throw new InvalidOperationException($"Expected {activeTimes.Count} pending reminders with the next due in {expectedDelay}, got {overview}.");
    }

    [Benchmark]
    public Task<ReminderOverview> GetRemindersOverview() => _storage.GetRemindersOverviewAsync(Now);
}
