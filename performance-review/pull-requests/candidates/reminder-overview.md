# Count active in-memory reminders and find their earliest due time in one pass

Replace the sort and materialization in `InMemoryReminderStorage.GetRemindersOverviewAsync` with a count and minimum over the existing values snapshot. Apply the same expiration and recurrence predicate to each row. [Storage method](../../../src/contrib/reminders/Akka.Reminders/Storage/InMemoryReminderStorage.cs#L319)

For 25,000 reminders, a lookup fell from 3.84 to 1.18 ms and from 989,081 to 200,713 B. At 10 reminders the timing was 697 versus 422 ns. Run `dotnet run -c Release --project performance-review/reminders/Overview.csproj` for `ReminderOverviewBenchmarks`. This exercises scheduler-state loading through one in-memory lookup, with no competing writer. [Fixture](../../reminders/README.md) · [Raw samples](../../reminders/samples.csv)

Compare full overview results on an empty store, an expired one-off reminder, a pending recurring reminder past its delivery deadline, and two reminders with the same earliest time. Preserve the concurrent collection's snapshot boundary. Prior model tests cover this store. [Model tests PR #8986](https://github.com/akkadotnet/akka.net/pull/8986)
