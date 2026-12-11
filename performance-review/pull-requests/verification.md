# Standalone branch verification

All six implementation commits have `33d9226f02982fad4faafcc9002b14b0ff406a9c` as their sole parent. Each includes exactly one production file, the finding's regression tests, and its repository benchmark. Adaptive routing also adds the benchmark project's reference to Akka.Cluster.Metrics. The changed paths are disjoint across the six commits.

We compared the Git merge tree for each of the 15 branch pairs in both orders. Each pair merged cleanly and produced the same tree in either order. Merging the six branches together reproduced the intended 19 changed source, test and benchmark paths. The 18 candidate brief commits each add one Markdown file directly on the same base. The review archive holds the shared experiments and raw measurements.

| Implementation branch | Production file | BenchmarkDotNet filter |
|---|---|---|
| `feature/perf-streams-delimiter` | [Framing.cs](../../src/core/Akka.Streams/Dsl/Framing.cs) | `*Delimiter_DecodeFalsePrefixes` |
| `feature/perf-streams-sliding` | [Ops.cs](../../src/core/Akka.Streams/Implementation/Fusing/Ops.cs) | `*Sliding_Overlapping_Windows_Throughput` |
| `feature/perf-streams-seq-sink` | [Sinks.cs](../../src/core/Akka.Streams/Implementation/Sinks.cs) | `*Sink_Seq_Throughput` |
| `feature/perf-delivery-chunk-tail` | [ProducerControllerImpl.cs](../../src/core/Akka/Delivery/Internal/ProducerControllerImpl.cs) | `*ChunkedDeliveryBenchmarks.Deliver` |
| `feature/perf-adaptive-routing` | [ClusterMetricsRouting.cs](../../src/contrib/cluster/Akka.Cluster.Metrics/Routing/ClusterMetricsRouting.cs) | `*AdaptiveRoutingBenchmarks.Deliver` |
| `feature/perf-gcounter` | [GCounter.cs](../../src/contrib/cluster/Akka.DistributedData/GCounter.cs) | `*GCounterBenchmarks.IncrementAndResetDelta` |

## Other review work

The concurrent correctness review also changed `Framing.cs` and `FramingSpec.cs`. Its simple-framing limit fix at `debaf2690565` merged cleanly with the delimiter branch in both orders. The reliable-delivery branch also merged cleanly with the event-sourced queue's partial-chunk fix (`bd1a7b3d0a9e`). The adaptive routing branch merged cleanly with the zero-weight bucket fix (`05797aa740bc`) and the gossip smoothing fix (`c36df0839107`). These checks compare Git trees at the named commits.

Three future implementation scopes share files with the concurrent fixes. Review the escape handling in `fix/review-json-framing-escapes` when changing the JSON scanner, the tag handling in `fix/review-embedded-tag-roundtrip` when changing the forward tag query, and `fix/review-reminder-timeout-scan` when narrowing SQLite cancellation reads. The cluster metrics merge brief also relies on the smoothing order exercised by the gossip fix. [JSON framing](candidates/json-object-framing.md) · [SQLite tag pages](candidates/sqlite-tagged-pages.md) · [SQLite reminder cancellation](candidates/reminder-cancellation-keys.md) · [Cluster metrics](candidates/cluster-metrics-update.md)

## Isolated Release runs

Each branch was checked out at the commit listed in the [PR index](README.md), directly on the reviewed base. Its unit-test and benchmark projects built in Release with zero warnings and errors. VSTest ran the focused filter listed in its PR body against the binaries built for that commit. BenchmarkDotNet ran the branch's new workload with one warmup and one measured invocation per parameter case. All 140 tests and 12 benchmark cases passed.

| PR branch | Regression tests passed | Benchmark parameter cases executed |
|---|---:|---:|
| `feature/perf-streams-delimiter` | 45 | 2 |
| `feature/perf-streams-sliding` | 7 | 1 |
| `feature/perf-streams-seq-sink` | 4 | 1 |
| `feature/perf-delivery-chunk-tail` | 58 | 3 |
| `feature/perf-adaptive-routing` | 9 | 2 |
| `feature/perf-gcounter` | 17 | 3 |

## Measurements

Performance claims in the PR bodies come from the earlier Release comparisons against the pinned base. The separate branch checks build the repository benchmark and exercise each parameter once as a smoke run. Their timing values serve only to establish execution. [Streams and reliable delivery data](../validation/README.md) · [Adaptive routing and GCounter data](../validation/cluster.md)
