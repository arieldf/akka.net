# Distributed runtime rescan

Reviewed commit `33d9226f0`. Three additional candidates reached comparative testing. The benchmark project references the checkout's assemblies. Two scripts generate renamed copies of GCounter and the adaptive routing class in `obj/` with the candidate changes. The metrics comparison calls the production `Update` method and compares it with a replacement method using the same production data types.

## Measured counter and sample costs

Times are BenchmarkDotNet means per operation on .NET 10. At 16 contributors an increment/reset fell from 1.86 µs to 0.50 µs. At the standard six metrics per node, indexing the old sample saved about 3 µs and 2.1 KB per overlap. The practical effect of the second change scales with the number of overlapping nodes in a gossip and the frequency of those gossips. [All measured iterations](results.csv)

| Workload | Cardinality | Current | Candidate | Current B/op | Candidate B/op |
|---|---:|---:|---:|---:|---:|
| Counter write/reset | 1 node | 503 ns | 310 ns | 880 | 576 |
| Counter write/reset | 16 nodes | 1.86 µs | 496 ns | 1,072 | 768 |
| Counter write/reset | 128 nodes | 10.96 µs | 618 ns | 1,264 | 960 |
| Sample update | 6 names | 5.50 µs | 2.43 µs | 4,264 | 2,128 |
| Sample update | 32 names | 79.99 µs | 12.17 µs | 17,852 | 8,241 |
| Sample update | 128 names | 1.043 ms | 57.79 µs | 69,553 | 32,291 |

## GCounter local writes

`GCounter.Increment` builds its replacement with the state constructor, which adds every component to compute `Value`. The Replicator calls `ResetDelta` after modification and this computes the same total again. With N historical contributing nodes a local update visits N components twice, in addition to the immutable map update. A private constructor can take the known total. The increment passes `unchecked(Value + n)` and the reset passes `Value`. Merge, pruning, incoming state construction and delta construction keep their existing paths. The two removed sums also disappear when a PNCounter performs the corresponding component update/reset. [GCounter](../../../src/contrib/cluster/Akka.DistributedData/GCounter.cs) · [Replicator](../../../src/contrib/cluster/Akka.DistributedData/Replicator.cs) · [PNCounter](../../../src/contrib/cluster/Akka.DistributedData/PNCounter.cs)

One benchmark operation increments the same writer and resets its delta. The pre-existing map contains 1, 16 or 128 contributors. The checks compare per-node state and delta state, component and total overflow, a zero increment, repeated reset, divergent delta merge, prune and cleanup. The experiment excludes actor messaging, replication, serialization and time between writes. Wire fixtures and multi-node behavior were outside this benchmark.

The 425-item open tracker snapshot and the all-state search for `"GCounter"` (14 hits) yielded no direct overlap. Recent work changed equality and hashing, causal merges and durable writes, and the V2 wire format. Preserve the existing state-based constructor for readers and never infer state equality from the aggregate. [Equality PR #9227](https://github.com/akkadotnet/akka.net/pull/9227) · [Causal merges and durable writes PR #9209](https://github.com/akkadotnet/akka.net/pull/9209) · [V2 PR #9174](https://github.com/akkadotnet/akka.net/pull/9174)

## NodeMetrics sample updates

`MetricsGossip` calls `NodeMetrics.Update` for each overlapping node. Update forms every pair of metrics from the two samples to find equal names. Each sample already holds an immutable hash set whose equality and hash code use the name. The candidate looks up each latest sample in the current set, preserving earlier-plus-later EWMA update order, tied-timestamp precedence, and both unions for one-sided keys. At M distinct names on each side this removes the M² pair enumeration. The built-in collector has up to six names, and samples and gossips at three-second intervals by default. Larger sets represent custom collectors. Prioritize using actual cluster size and collector cadence. [NodeMetrics](../../../src/contrib/cluster/Akka.Cluster.Metrics/Serialization/NodeMetrics.cs) · [MetricsGossip](../../../src/contrib/cluster/Akka.Cluster.Metrics/Serialization/MetricsGossip.cs) · [Collector](../../../src/contrib/cluster/Akka.Cluster.Metrics/Collectors/DefaultCollector.cs) · [Intervals](../../../src/contrib/cluster/Akka.Cluster.Metrics/reference.conf)

One benchmark operation merges two fully overlapping snapshots with 6, 32 or 128 names. Verification additionally uses partial and disjoint sets, an empty set, both timestamp orders, ties, mixed smoothed and plain metrics, and a mismatched address. `NodeMetrics.Equals` only checks the address, so verification instead compares each value and optional EWMA. Wire encoding, whole-gossip filtering, actor scheduling and the collection of OS metrics are outside the timed operation.

The all-state searches for `"NodeMetrics"` (10 hits) and `"MetricsGossip"` (2 hits) found previous model separation and a smoothing fix for the collector. Open issue #7574 proposes a public type reorganization. This candidate only changes how two snapshots locate a shared metric. [Open issue #7574](https://github.com/akkadotnet/akka.net/issues/7574) · [Collector smoothing PR #9102](https://github.com/akkadotnet/akka.net/pull/9102) · [Model separation PR #7067](https://github.com/akkadotnet/akka.net/pull/7067)

## Adaptive routing selection

`AdaptiveLoadBalancingRoutingLogic.Select` tests whether the routees have changed using `oldRoutees.Equals(routees.ToImmutableArray())`. ImmutableArray equality checks for the same backing array. The conversion copies every nonempty input array, so each message misses the cache even on the normal `Router.Route` path with a stable private routee array. Every miss reweights all known metrics, copies the routees twice more, rebuilds their cumulative weight buckets and tries to publish another snapshot. The candidate checks the cached immutable snapshot against the input, element by element using object identity. On a miss one new immutable snapshot serves both the buckets and the published state. [Routing logic](../../../src/contrib/cluster/Akka.Cluster.Metrics/Routing/ClusterMetricsRouting.cs) · [Bucket construction](../../../src/contrib/cluster/Akka.Cluster.Metrics/Routing/WeightedRoutees.cs) · [Router](../../../src/core/Akka/Routing/Router.cs)

The public `Select` API accepts a mutable array. Caching that array by identity would miss in-place replacements and reordering. Value equality also conflates equal wrappers around the same actor, so the method could return a wrapper absent from its input. The candidate uses reference checks for each positioned element and restricts cache reuse to the three built-in CPU, memory and mix singleton selectors. Custom selectors can depend on other state and continue recomputing. An incoming `MetricsChanged` rebuilds weights for the stored routees and swaps the snapshot using the existing atomic update. A stable selection reads the new weights on its next call.

The benchmark invokes actual `Select` and `MetricsChanged` code on a cluster ActorSystem using the in-memory TestTransport. The default mix selector sees CPU samples from four addresses. Each operation chooses one routee. One workload keeps the same routees, and the other alternates between two disjoint sets of the same size every call. Selecting and building buckets are timed. Delivery, network transmission, actor scheduling and metrics event delivery are outside measurement. Checks cover replacement of an equal wrapper in the same input array, reordering, empty input, capacity changing to zero and back on metrics events, and a custom selector whose external weight changes between calls.

| Routees | Membership on each call | Current, runs 1 / 2 | Candidate, runs 1 / 2 | Current B/op | Candidate B/op |
|---:|---|---:|---:|---:|---:|
| 4 | Stable | 39.81 / 21.75 µs | 45.62 / 45.79 ns | 8,480 | 0 |
| 4 | Alternates | 9.75 / 10.03 µs | 10.99 / 9.85 µs | 8,480 | 8,368 |
| 64 | Stable | 13.25 / 12.21 µs | 105.42 / 101.12 ns | 10,160 | 0 |
| 64 | Alternates | 13.49 / 12.95 µs | 14.08 / 12.46 µs | 10,160 | 9,088 |

At 64 stable routees the two separate processes reproduced a 121–126× speedup and eliminated all 10,160 measured bytes per selection. With all routees changing every call the 64-routee candidate was 4% slower in the first process and 4% faster in the repeat, saving 1,072 bytes each time. The first four-routee baseline was an outlier in both processes. Its mean moved from 39.81 to 21.75 µs across runs and was substantially higher than the alternating four-routee baseline, though both rebuild weights on every call. Use the 64-routee results to size the opportunity. Stable pools and groups are the strongest use case. [Run 1](adaptive.csv) · [Fresh process repeat](adaptive-repeat.csv)

All-state queries returned 3 hits for the exact class name, 0 for `"WeightedRoutees"` and 4 for `"adaptive load balancing"`. The snapshot of open items held no direct match. Git blame traces the condition to the original implementation. Later work extracted the metrics callback interface and fixed the use of moving averages in the collector. [Original implementation PR #4126](https://github.com/akkadotnet/akka.net/pull/4126) · [Routing interface PR #5237](https://github.com/akkadotnet/akka.net/pull/5237) · [Half-life issue #9097](https://github.com/akkadotnet/akka.net/issues/9097)

## Additional paths inspected

| Subsystem | Paths and disposition |
|---|---|
| Classic remoting and DotNetty | Inspected `Remote/MessageSerializer.cs`, `RemoteWatcher.cs`, and `Transport/DotNetty/{TcpTransport,BatchWriter}.cs`. The previous inbound payload finding overlaps open [PR #8223](https://github.com/akkadotnet/akka.net/pull/8223). The DotNetty channel hands off read buffers across actor boundaries and writes asynchronously. Removing copies needs a correct ownership/lifetime contract across a complete socket write. |
| Artery | Inspected `ArteryEnvelopeCodec`, `ArteryBatchEncodeStage`, `LaneWriteBatchStage` and `ArteryRefCaches`. Pooled writers, segmented batches and UID-checked ref lookup are present. Changing buffer handoff or association ownership warrants transport-level tests and representative loads. [Outbound copy elimination PR #9123](https://github.com/akkadotnet/akka.net/pull/9123) |
| Classic cluster | Inspected `ClusterHeartbeat`, `MembershipState`, `Gossip` and SBR `DowningStrategy`. Node-ring reconstruction follows membership changes. Split-brain resolution filters graph state during decisions. The earlier seen-only gossip candidate already covers the common unchanged member-set case. |
| Cluster sharding | Inspected the local/cached shard branches in `ShardRegion`, allocation in `ShardCoordinator`, passivation in `Shard`, and `LeastShardAllocationStrategy.RebalancePhase1`. Cached shard routing uses dictionary lookups. Capping the list of surplus shards earlier would affect rebalance work, which also depends on ordering and the configured rebalance limit. Remembered-entity batching is covered by the original review. |
| Cluster Tools | Inspected contact refresh and active forwarding in `Client/ClusterClient`, `Singleton/ClusterSingletonProxy`, and grouped routing in `PublishSubscribe/Internal/Topics`. Grouped publication constructs a routee array per delivery. A persistent array changes what custom `RoutingLogic` can observe or mutate and needs invalidation for subscribe, unsubscribe and termination. Subscriber lifetime work is open. [Issue #9200](https://github.com/akkadotnet/akka.net/issues/9200) |
| Distributed Data and LightningDB | Inspected `Replicator`, `DeltaPropagationSelector`, the counter and dictionary CRDTs, and `LmdbDurableStore`. Public point lookups bypass materialized dictionary snapshots. Delta selection materializes sorted ranges and uses sequence bounds for dissemination and cleanup. LMDB already batches write-behind updates in a single transaction. Large multivalue updates have [issue #8612](https://github.com/akkadotnet/akka.net/issues/8612). |
| Cluster metrics and adaptive routing | Traced `ClusterMetricsCollector` through `MetricsGossip`, `NodeMetrics`, `Metric` and `DefaultCollector`. The V2 `MetricsGossipFormatter` sorts nodes and metric names for stable output. Hash lookup in sample merging avoids changing that representation. |
| Serialization V2, generator, native and contrib | Inspected nested envelope handling in `AkkaSerializer`, address/path formatters, incremental generator emission for immutable collections and deterministic map iteration, Hyperion's stream/byte-array bridge, and the hosting AOT app's built-in codec and CRDT type-witness scenarios. Build-time generator work and native publish/startup were reviewed separately from runtime actor cost. AOT scenarios assert compatibility and are unsuitable as throughput benchmarks. MessagePack 4 and the remaining built-in migrations already have [PR #9228](https://github.com/akkadotnet/akka.net/pull/9228) and [epic #8675](https://github.com/akkadotnet/akka.net/issues/8675). |

## Reproduction

Run from the repository root with the pinned SDK, Python 3.12 or later, and BenchmarkDotNet 0.15.8. Choose a new temporary directory. The baseline stage reconstructs the original source from Git and builds both prototypes alongside it. This also works from a checkout that already includes either optimization.

```sh
work=/tmp/akka-distributed-review
python3 performance-review/validation/distributed.py baseline "$work"
dotnet "$work/baseline/Akka.Cluster.Benchmarks.dll" --filter '*' --artifacts "$work/prototypes"
```

For an offline restore, pass `--source "$HOME/.nuget/packages"` to the baseline command when the package cache is populated. Each group requests three warmups and seven measured iterations of 100 ms. MemoryDiagnoser reports managed allocation per operation.

To compare working-tree changes in the two production modules against the baseline using the same benchmark assembly, continue in the same work directory.

```sh
python3 performance-review/validation/distributed.py patched "$work"
python3 performance-review/validation/distributed.py measure "$work"
```

The patched stage overlays the changed library files in the temporary source tree, builds each library in Release, replaces its assembly in a copy of the baseline runner, and reruns the semantic checks. The timed methods call the actual `AdaptiveLoadBalancingRoutingLogic.Select` and `GCounter.Increment(...).ResetDelta()` on each revision. The prototype types participate in untimed setup and verification. The two process pairs use opposite revision orders. The output directory contains `results.csv`, iteration reports, and a `versions.json` file with hashes of the patched sources, the runner, and each library assembly. [Runner](../../validation/distributed.py)

To include actor delivery, build the repository's benchmark project and run the dispatch stage after preparing both revisions.

```sh
dotnet build -c Release src/benchmark/Akka.Cluster.Benchmarks
python3 performance-review/validation/distributed.py dispatch "$work"
```

This stage copies the Release cluster benchmark executable and dependencies to two temporary folders, then substitutes each revision's verified `Akka.Cluster.Metrics.dll`. Each iteration routes batches of 1,024 messages through a local adaptive pool and waits for the recipients to process them. BenchmarkDotNet reports time and managed bytes per message. Both 4-routee and 64-routee pools run twice per revision in opposite process orders. The consolidated measurements are in `$work/dispatch/results.csv`. [Actor delivery workload](../../../src/benchmark/Akka.Cluster.Benchmarks/Routing/AdaptiveRoutingBenchmarks.cs)

A focused churn control runs the four-routee case on its own. In each fresh process it warms the same production selection method for at least four seconds, then records 12 consecutive rounds of 32,768 calls. Every call replaces all four routees. An untimed check verifies that each returned routee belongs to the newly supplied group. Elapsed time includes storing the returned references into a preallocated array. Allocations count managed bytes on the calling thread. Two process pairs use opposite revision orders and write 48 rounds to `$work/churn/results.csv`. [Control workload](../../validation/churn/Program.cs) · [48 recorded rounds](../../validation/cluster-churn.csv)

```sh
python3 performance-review/validation/distributed.py churn "$work"
```
