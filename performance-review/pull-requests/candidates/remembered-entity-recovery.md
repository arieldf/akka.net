# Remove started entities from the existing sharding recovery set

In `RememberEntityStarter.OnStartBatch(int)`, take the next batch directly from the remaining IDs and remove those IDs from the immutable set. Preserve the set comparer, start rate and acknowledgment bookkeeping. [Recovery batching](../../../src/contrib/cluster/Akka.Cluster.Sharding/Internal/RememberEntityStarter.cs#L134)

Partitioning 5,000 IDs into batches of five dropped from 583 ms to 2.25 ms and from 153 MiB to 1.19 MiB in total collection work. The default pacing for this opt-in strategy spreads those batches over about 100 seconds. Run `dotnet run -c Release --project performance-review/distributed/Dist.csproj -- --filter '*Recovery*'`. Timers, actor starts and journal latency are outside this fixture. [Scope](../../distributed/README.md) · [Benchmark summary](../../distributed/summary.md)

Test an acknowledgment between timer ticks, a missing acknowledgment that causes a retry, and a final partial batch. PR #8361 addressed timer interactions in these tests. [Starter tests](../../../src/contrib/cluster/Akka.Cluster.Sharding.Tests/Internal/RememberEntitiesStarterSpec.cs) · [PR #8361](https://github.com/akkadotnet/akka.net/pull/8361)
