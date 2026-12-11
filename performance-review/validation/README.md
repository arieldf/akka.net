# Validation of the four implemented optimizations

All four working-tree patches reduced completion time on their target workloads. The comparison used upstream commit `33d9226f02982fad4faafcc9002b14b0ff406a9c` and the local Release build on macOS x64, .NET 10.0.14, SDK 10.0.403. The benchmarks ran serially within the review on a shared host. Absolute timings varied, especially for actor scheduling and shorter graphs. [Original assessment](../README.md)

| Public workload | Baseline → patched | Managed bytes per operation, baseline → patched |
|---|---:|---:|
| Delimiter framing, 512 four-line paragraphs | 17.22 → 0.96 ms per graph (18.0×) | 50,434 → 50,403 |
| Delimiter framing, 512 single-line paragraphs | 0.76 → 0.65 ms per graph | 50,397 → 50,441 |
| Sliding, 512 windows of width 256 | 10.11 → 1.28 ms per graph (7.9×) | 6,705,386 → 559,358 |
| Sliding, 512 windows of width 16 | 1.14 → 0.85 ms per graph | 617,626 → 285,958 |
| Sink.Seq, 10,000 integers | 8.99 → 5.09 ms per graph (1.8×) | 6,689,596 → 514,615 |
| Sink.Seq, 100 integers | 0.287 → 0.221 ms per graph | 65,126 → 35,302 |
| Reliable delivery, 256 × 1 KiB | 3.14 → 1.12 ms per message (2.8×), reverse-order pair 3.11 → 1.05 ms (2.9×) | 2,928,655 → 1,416,617 in first pair |
| Reliable delivery, 32 × 1 KiB | 0.144 → 0.102 ms, reverse-order pair 0.118 → 0.101 ms | 179,810 → 159,306 in first pair |
| Reliable delivery, 1 × 1 KiB | 32.2 → 32.0 µs, reverse-order pair 50.4 → 36.7 µs | About 7.6 KB throughout |

Streams values are medians across seven alternating process pairs that materialized the graph and consumed its outputs. All 84 measurements matched their expected checksums. The single-line control has no false delimiter prefixes. Local reliable delivery used two BenchmarkDotNet process pairs in opposite orders. The harness verifies every byte and sends an acknowledgment. Its time includes local actors and chunk reconstruction. Durable recovery was covered by unit tests. [Streams graph samples](graphs.tsv) · [Delivery iteration results](delivery.csv)

## Repository benchmark suite

The new cases in `Akka.Benchmarks` also completed against both revisions. The same benchmark assembly and dependency set drove both, with baseline copies of `Akka.dll` and `Akka.Streams.dll` in a separate directory. These means come from one process per revision, patched first, two warmups and five requested iterations. BenchmarkDotNet reports per emitted frame, window, or collected element. [Iteration results](official.csv)

| Benchmark | Baseline → patched | Managed bytes per unit |
|---|---:|---:|
| Three failed delimiter prefixes, 64-byte payload | 2.75 → 0.81 µs/frame | 153 → 153 |
| Three failed delimiter prefixes, 1,024-byte payload | 35.15 → 0.72 µs/frame | 153 → 153 |
| Sliding, width 256 | 20.78 → 1.72 µs/window | 13,077 → 1,071 |
| Sink.Seq, 10,000 integers | 672 → 274 ns/element | 669 → 51 |

The delimiter workload makes the dependence on the distance between possible prefixes visible. Current code resumes one byte past the rejected position, avoiding repeated searches through bytes it already examined. [Scanner](../../src/core/Akka.Streams/Dsl/Framing.cs#L391) · [Benchmark](../../src/benchmark/Akka.Benchmarks/Streams/FramingBenchmarks.cs)

## Correctness

All 152 selected tests passed in Release. The scope was 56 framing, JSON framing, sliding and sequence sink tests, 58 reliable-delivery tests, two event-sourced producer queue restart tests, and the 36-test API suite. Added coverage exercises overlapping and fragmented delimiters, retained immutable windows, independent sink materializations, and ordered recovery from a partially persisted sequence of chunks. The first API run had one unrelated currency-format expectation under the host locale. Repeating that suite with `LANG=en_US.UTF-8` and `LC_ALL=en_US.UTF-8` passed all 36 cases. Solution-wide and multi-node test runs remain outside this validation.

## Reproduction

Run from the checkout root. Use an empty temporary directory for the core comparison. To reproduce the two delivery pairs, run before/after, then after/before with separate artifact directories.

```sh
python3 performance-review/streams/graph/run.py --current
python3 performance-review/core/prepare.py . /tmp/akka-review-core --working-tree
dotnet /tmp/akka-review-core/before/Runner/bin/Release/net10.0/Runner.dll --filter '*ChunkDelivery*'
dotnet /tmp/akka-review-core/after/Runner/bin/Release/net10.0/Runner.dll --filter '*ChunkDelivery*'
dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --inProcess --warmupCount 2 --iterationCount 5 --iterationTime 150 --filter '*Delimiter_DecodeFalsePrefixes' '*Sliding_Overlapping_Windows_Throughput' '*Sink_Seq_Throughput'
```
