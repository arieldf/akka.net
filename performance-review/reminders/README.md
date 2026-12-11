# In-memory reminder overview

The current method sorts active reminders and reads the count and the first due time. Both values can be derived in one pass over the existing values snapshot. This preserves the concurrent dictionary snapshot boundary. Pending recurring reminders beyond their delivery deadline still count. The benchmark calls the public storage method for the baseline and uses the same populated storage and reminder types for the candidate. Reflection obtains the underlying dictionary during setup, outside measurement. Setup checks the full overview result for equality. [Storage method](../../src/contrib/reminders/Akka.Reminders/Storage/InMemoryReminderStorage.cs#L319) · [Benchmark](Program.cs)

| Stored reminders | Current mean | One-pass mean | Allocated per call |
|---:|---:|---:|---:|
| 10 | 697 ns | 422 ns | 1,040 → 264 B |
| 1,000 | 95.4 µs | 31.7 µs | 38,697 → 8,184 B |
| 25,000 | 3.84 ms | 1.18 ms | 989,081 → 200,713 B |

The fixture mixes one-off and recurring reminders with expired and live deadlines and deterministic randomized due times. `GetRemindersOverviewAsync` is used when loading scheduler state. The SQL providers have a separate aggregation path. The timed results cover one in-memory overview call without competing writers. [BenchmarkDotNet summary](summary.md) · [Raw workload iterations](samples.csv)

```sh
dotnet run -c Release --project performance-review/reminders/Overview.csproj
```
