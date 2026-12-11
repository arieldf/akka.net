## Change

For the standard immutable hash set, take the next constant-rate recovery batch and remove just those IDs from the existing set. When all remaining IDs fit in one batch, dispatch the set itself. Other set implementations and comparers retain the original single-snapshot partition and default entity-ID comparison. Acknowledgment, retry, pacing and the all-at-once strategy use their existing paths.

## Measurements

With 5,000 remembered IDs, starting the first batch of five took 1.30 ms → 19.16 µs in the first pair and 1.25 ms → 24.40 µs in reverse process order. Five pending IDs took 65.85 µs → 63.40 µs in the first pair and 77.36 µs → 67.64 µs in reverse process order. Each operation creates and stops a local starter and verifies five dispatches. The timer interval, entity startup, journal and total shard-recovery time are outside the measurement.

The initial version subtracted even a batch containing every remaining ID. That version took longer at five IDs in both process orders, including the isolated five-ID control. Dispatching the complete set directly saved 510–605 B per five-ID operation against the original production baseline across the four final comparisons. The longer-warmup, five-ID-only timings were 35.58 → 11.45 µs and 15.44 → 12.78 µs. Actor startup and shutdown make the small-input timing variable.

## Verification

11 focused tests passed in Release. The virtual-clock tests exercise an early acknowledgment, a retry, a final partial batch and case-sensitive acknowledgment after partitioning a custom input set. [Previous timer test fix #8361](https://github.com/akkadotnet/akka.net/pull/8361)

```sh
dotnet test src/contrib/cluster/Akka.Cluster.Sharding.Tests/Akka.Cluster.Sharding.Tests.csproj -c Release --filter 'FullyQualifiedName~RememberEntitiesStarter|FullyQualifiedName~RememberEntitiesShardIdExtractorChangeSpec|FullyQualifiedName~RememberEntitiesBatchedUpdatesSpec|FullyQualifiedName~RememberEntitiesShardStoreSpec'
dotnet run -c Release --project src/benchmark/Akka.Cluster.Benchmarks -- --filter '*RememberEntityStarterBenchmarks.StartFirstBatch'
```
