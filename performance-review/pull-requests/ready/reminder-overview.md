The reminder scheduler reads the pending count and next due time at startup, after a successful schedule, and after cancellations. The in-memory store previously sorted every active reminder and materialized a list to produce those two values.

`GetRemindersOverviewAsync` now counts active rows and finds the earliest `When` in one pass over the existing `ConcurrentDictionary.Values` snapshot. One-off reminders drop out at their delivery deadline. Pending recurring reminders remain visible so the scheduler can roll them forward. An overdue reminder yields a negative delay, and an empty result returns `ReminderOverview.Empty`.

## Measurements

At 25,000 seeded reminders, the parent took 3.60× as long per call in the first pair and 6.78× as long in reverse process order. The baseline varied substantially across processes. Managed allocation fell by 79–80%. BenchmarkDotNet measured the public call in opposite process orders on .NET 10.0.14, macOS x64. Times and managed bytes per call are shown as parent → change. Each timing is one overview read with no competing writer.

| Pending rows seeded | Time, first pair | Time, reverse pair | B/op, first pair | B/op, reverse pair |
|---:|---:|---:|---:|---:|
| 0 | 340.4 ns → 268.4 ns | 364.7 ns → 273.6 ns | 376 → 104 | 376 → 104 |
| 10 | 672.7 ns → 404.2 ns | 630.4 ns → 410.9 ns | 1,040 → 264 | 1,040 → 264 |
| 1,000 | 92.49 µs → 42.57 µs | 112.21 µs → 38.33 µs | 38,708 → 8,185 | 38,707 → 8,185 |
| 25,000 | 4.26 ms → 1.18 ms | 7.26 ms → 1.07 ms | 993,614 → 200,808 | 976,992 → 200,808 |

All 119 focused reminder tests passed in Release.

The BenchmarkDotNet fixture seeds the public in-memory store with 0, 10, 1,000, or 25,000 rows. Its fixed data includes live one-offs, expired one-offs, and recurring reminders. Setup validates the count and delay before timing each overview read.

## Reproduction

From the PR checkout, run the same fixture against the parent and the change in sequence.

```bash
project=src/contrib/reminders/Akka.Reminders.Benchmarks
revision=$(git rev-parse HEAD)
git worktree add --detach ../reminder-overview-parent "${revision}^"
git -C ../reminder-overview-parent checkout "$revision" -- \
  "$project/Program.cs" "$project/InMemoryReminderOverviewBenchmarks.cs"
(cd ../reminder-overview-parent && dotnet run -c Release --project "$project" -- --in-memory-overview)
dotnet run -c Release --project "$project" -- --in-memory-overview
```

The in-memory storage tests cover equal due instants with different offsets, retries with a distinct original due time, the exact expiration boundary, and a sole reminder due at `DateTimeOffset.MaxValue`.

```bash
dotnet test -c Release src/contrib/reminders/Akka.Reminders.Tests/Akka.Reminders.Tests.csproj \
  --filter 'FullyQualifiedName~InMemoryReminderStorageSpecs|FullyQualifiedName~ReminderOverviewSpecs|FullyQualifiedName~LocalReminderSpecs|FullyQualifiedName~ModelRegressionSpecs|FullyQualifiedName~RecurringConformanceSpecs'
```
