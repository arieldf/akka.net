# Cluster and remoting performance measurements

From the repository root, run the following commands. The project takes its Akka dependencies from this checkout. BenchmarkDotNet uses the in-process toolchain, three warmups and seven target iterations per case. Each case checks its result during setup.

```sh
dotnet run -c Release --project performance-review/distributed/Dist.csproj -- --filter '*' --artifacts /tmp/akka-distributed-results
```

| Workload | What one operation covers | Scope and compatibility |
| --- | --- | --- |
| Recovery | Partition every remembered entity ID into batches of five. Compare rebuilding the remaining set with removing the current batch from it. | Extracted from `RememberEntityStarter.OnStartBatch(int)`. The opt-in constant strategy starts five entities every 100 ms by default. The measured savings are CPU and allocation across the batches. The timer, actor creation, acknowledgements and journal operations are outside the measurement. Preserve set comparers, account for IDs acknowledged between ticks and keep retry behavior. [Original port](https://github.com/akkadotnet/akka.net/pull/5857) |
| Placement | Select one deployment target with eight allowed routees per eligible node and one unfilled slot overall. Compare counting all routees separately per node with computing each routee's full address once and tallying by address. | Extracted from `ClusterRouterPoolActor.SelectDeploymentTarget`. Uses repository address and routee types and in-memory actor refs. Runs during placement or replenishment. Keep total and per-node limits, first-in-order tie breaks, local address normalization, and counting of ineligible routees toward the total. [Related startup fix](https://github.com/akkadotnet/akka.net/pull/4272) |
| MemberDiff | Compare the actual `ClusterEvent.DiffMemberEvents` to a shared-member-set check on distinct membership states constructed by applying `Gossip.Seen`. | Only the membership-event component of gossip publication is timed. Separately constructed sets still need the full diff. Removals must be emitted before additions when the incarnation at one address changes. [Ordering fix](https://github.com/akkadotnet/akka.net/pull/9000) |
| ClassicPayload | Decode an already parsed protobuf string payload with the actual classic `MessageSerializer.Deserialize` and primitive serializer. The candidate borrows the protobuf payload and UTF-8 manifest. It includes a serializer type check and delegates other serializers to the existing path. | Warm local actor system, legacy .NET Core type manifest, ASCII strings. Excludes parsing the protobuf envelope, dispatch and transport. Keep custom serializers' existing byte-array behavior. [Primitive V2 support](https://github.com/akkadotnet/akka.net/pull/8719) · [Artery manifest support](https://github.com/akkadotnet/akka.net/pull/9072) · [Outbound protobuf copy elimination](https://github.com/akkadotnet/akka.net/pull/9123) |

## Measurements

A warm Release run on .NET 10.0.14 completed all 22 BenchmarkDotNet cases. Process priority elevation was unavailable, and other build or benchmark processes could use the machine. Interpret small timing differences with the reported uncertainty. For the member-set guard, the estimated branch time is at the overhead-subtraction floor. The old cost and observed allocation removal are the meaningful figures.

| Workload | Mean time, current → candidate | Allocated per operation, current → candidate |
| --- | --- | --- |
| Constant recovery, 5,000 IDs across 1,000 batches | 583.43 ms → 2.25 ms | 152.98 MiB → 1.19 MiB |
| Single pool placement, 64 eligible nodes / 511 routees | 213.38 µs → 48.42 µs | 12,577 B → 2,274 B |
| Single pool placement, 4 nodes / 31 routees | 1.30 µs → 2.93 µs | 1,176 B → 480 B |
| Seen-only membership diff, 128 nodes | 60.52 µs → below reliable resolution | 39,603 B → 0 B |
| Classic primitive decode, 1 KiB | 532 ns → 363 ns | 3,216 B → 2,072 B |
| Classic primitive decode, 64 KiB | 149.95 µs → 147.02 µs (intervals overlap) | 196,882 B → 131,226 B |

The open pipe-transport comparison PR already replaces the classic protobuf payload copy with a memory-backed decode. The benchmark also checks for the primitive serializer and borrows the manifest. This is evidence for the existing effort. [PR #8223](https://github.com/akkadotnet/akka.net/pull/8223/files)

The single-pass placement tally loses at four nodes. A change here needs a representative placement profile and a small-pool regression control. Entity recovery remains timer-paced, so the 5,000-ID experiment estimates aggregate collection work over roughly 100 seconds at the configured default constant rate. The [measured iterations](samples.csv) include each underlying workload observation before outlier removal. The [BenchmarkDotNet summaries](summary.md) include the published means, errors and allocation measurements for every case.
