# Skip TestKit virtual-clock scans before the earliest due timer

Track a lower bound for the earliest due tick inside the existing `TestScheduler` gate. Update it when scheduling and when claiming due keys. `Advance` can return after updating the clock while virtual time is still below that bound. The production scheduler uses a separate implementation. [Advance and InternalSchedule](../../../src/core/Akka.TestKit/TestScheduler.cs#L56)

Advancing one tick with 1,024 future buckets fell from 14.70 µs and 8,544 B to 29.3 ns and zero bytes. Scheduling and then draining 1,024 callbacks improved 7% on mean with overlapping sample ranges. Run `dotnet run -c Release --project performance-review/rescan/runtime/Runtime.csproj -- --filter '*TestClock*'` for both idle and drain controls. [Workload](../../rescan/runtime/README.md) · [Raw results](../../rescan/runtime/results.csv)

Test same-tick FIFO, a new earlier timer, virtual-time reentry from a callback, a throwing callback, repeated schedules and concurrent scheduling. PR #8996 introduced the current synchronization guarantees. [Scheduler tests](../../../src/core/Akka.TestKit.Tests/TestSchedulerTests.cs) · [PR #8996](https://github.com/akkadotnet/akka.net/pull/8996)
