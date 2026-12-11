# Adaptive routing and GCounter production validation

With 64 stable routees, a local adaptive pool delivered a batch of 1,024 messages **24–27× faster** across two process pairs. The `GCounter` local increment and delta reset were **16.1–16.7× faster at 128 contributors** and **1.54–1.60× faster at one**.

## Changes and scope

Adaptive routing now compares the references in the caller's routee array, in order, against an immutable snapshot. With the built-in CPU, memory or default mix selector, stable routees reuse the weights calculated at the last routee or metrics update. Routee replacements take a single new snapshot. A custom selector can change its weights between metrics events, so the router continues to invoke it on every selection. Publication uses the existing atomic compare-and-set. [Routing change](../../src/contrib/cluster/Akka.Cluster.Metrics/Routing/ClusterMetricsRouting.cs) · [Routing tests](../../src/contrib/cluster/Akka.Cluster.Metrics.Tests/AdaptiveLoadBalancingRoutingLogicSpec.cs)

`GCounter.Increment` derives the total from the previous total and the increment. `ResetDelta` carries the total through unchanged. The total and components retain unsigned wraparound. Constructors that receive externally supplied state, divergent merges and delta construction still calculate totals from their own component maps. The optimization removes two scans of the full counter from an increment followed by a reset. An accumulated delta with many writers still incurs work proportional to the size of that delta. [Counter change](../../src/contrib/cluster/Akka.DistributedData/GCounter.cs) · [Counter tests](../../src/contrib/cluster/Akka.DistributedData.Tests/GCounterSpec.cs)

The upstream review included open issues, open PRs and closed history. Searches for `AdaptiveLoadBalancingRoutingLogic`, `WeightedRoutees` and `GCounter` surfaced the original adaptive router implementation and recent counter correctness and wire-format work. No direct active duplicate surfaced for either patch. [Tracker and technical review](../rescan/distributed/README.md) · [Original router PR #4126](https://github.com/akkadotnet/akka.net/pull/4126) · [Counter equality PR #9227](https://github.com/akkadotnet/akka.net/pull/9227)

## Measurements

The baseline was `33d9226f02982fad4faafcc9002b14b0ff406a9c`. Runs used BenchmarkDotNet and .NET 10.0.14 on a shared macOS x64 host. Each comparison used four fresh processes, baseline/patched followed by patched/baseline. For direct calls we built the two production assemblies in isolation and used the same benchmark executable throughout. For the delivery workload the runner copied the checkout-built benchmark executable and dependencies into two directories and replaced only the metrics library with its respective build. [Comparison driver](distributed.py) · [Local actor delivery workload](../../src/benchmark/Akka.Cluster.Benchmarks/Routing/AdaptiveRoutingBenchmarks.cs)

| Workload | First pair, baseline → patched | Reverse-order pair, baseline → patched | Managed B/op, first pair |
|---|---:|---:|---:|
| Deliver through a local pool, 4 stable routees | 20.25 → 0.64 µs/message | 21.11 → 0.49 µs/message | 4,448 → 0 |
| Deliver through a local pool, 64 stable routees | 13.38 → 0.56 µs/message | 13.63 → 0.51 µs/message | 6,130 → 0 |
| Select among 4 stable routees | 10.84 → 0.041 µs | 8.65 → 0.041 µs | 8,480 → 0 |
| Select among 64 stable routees | 10.68 → 0.094 µs | 11.07 → 0.094 µs | 10,160 → 0 |
| Replace all 4 routees per selection | 8.39 → 8.45 µs | 8.64 → 17.75 µs | 8,480 → 8,368 |
| Replace all 64 routees per selection | 11.08 → 11.02 µs | 10.98 → 10.91 µs | 10,160 → 9,088 |
| Increment and reset, 1 contributor | 468 → 304 ns | 478 → 299 ns | 880 → 576 |
| Increment and reset, 16 contributors | 1.51 → 0.42 µs | 1.59 → 0.41 µs | 1,072 → 768 |
| Increment and reset, 128 contributors | 8.59 → 0.53 µs | 8.95 → 0.54 µs | 1,264 → 960 |

The pool benchmark sends 1,024 messages using `Tell` and waits for all recipients to acknowledge the batch. Per-message time is batch completion time divided by 1,024. BenchmarkDotNet reports whole bytes per operation, so the shared batch overhead can round to zero. This measures local throughput with one fixed node sample. The separate route selection benchmark uses metrics for four addresses. The counter benchmark measures local CRDT work, including delta bookkeeping. Network transmission and replication are outside the timing. [Batch samples](cluster-delivery.csv) · [Method samples](cluster-methods.csv) · [Source and assembly hashes](cluster-builds.json)

**Four-routee churn warranted a separate check.** One of the two short BenchmarkDotNet pairs reported a slowdown from 8.64 to 17.75 µs when all four routees changed on every selection. We reran just that case in four fresh processes, warming each for four wall-clock seconds before 12 rounds of 32,768 selections. Every returned routee belonged to the expected group. Pair medians were **8.57 → 8.58 µs** and **8.40 → 8.10 µs**. Allocation fell from 8,480 to 8,368 B per selection. The large slowdown did not recur. The evidence supports a gain for stable pools and roughly flat time under continuous replacement. [All 48 control rounds](cluster-churn.csv)

## Correctness

The full `Akka.Cluster.Metrics.Tests` project passed 80 tests. The full `Akka.DistributedData.Tests` project passed 298, including counter, serializer and durable-store tests. Its one pre-existing skipped fuzz test is documented in issue #8219. All 36 API tests passed under the suite's expected US locale. The new regressions exercise equal-but-replaced routee wrappers, metric changes, custom selectors, concurrent senders, unsigned overflow, accumulated deltas, resets and divergent merges. [Fuzz test issue #8219](https://github.com/akkadotnet/akka.net/issues/8219)

All three node roles passed the existing adaptive router cluster integration spec. It exercises routing across the cluster and routee creation from configuration. Across both full module suites, the API suite and this multi-node spec, 417 tests or node roles passed and one was skipped. [Three-node router spec](../../src/contrib/cluster/Akka.Cluster.Metrics.Tests.MultiNode/ClustetMetricsRoutingSpec.cs)

## Reproduction

Run from the checkout root. Supply a new temporary directory. Run the timing stages serially. The driver checks every expected workload and records the time and managed allocation per operation.

```sh
python3 performance-review/validation/distributed.py baseline /tmp/akka-distributed-comparison
python3 performance-review/validation/distributed.py patched /tmp/akka-distributed-comparison
dotnet build src/benchmark/Akka.Cluster.Benchmarks/Akka.Cluster.Benchmarks.csproj -c Release
python3 performance-review/validation/distributed.py measure /tmp/akka-distributed-comparison
python3 performance-review/validation/distributed.py dispatch /tmp/akka-distributed-comparison
python3 performance-review/validation/distributed.py churn /tmp/akka-distributed-comparison
```
