# Akka.Streams performance review

The graph benchmark builds two Release versions of Akka.Streams from commit `33d9226f02982fad4faafcc9002b14b0ff406a9c` in a temporary directory. Both run the public DSL against the same source data, materializer and expected output checksum. The candidate changes three private stage implementations. Each graph traverses just one of those changed stages. The file-source comparison uses an isolated file-read loop.

| Complete graph workload | Baseline | Candidate | Speedup | Bytes per graph, before → after |
|---|---:|---:|---:|---:|
| Sliding(256, 1), 512 windows | 10.528 ms | 1.230 ms | 8.56× | 6,705,390 → 559,200 |
| Sliding(16, 1), 512 windows | 1.319 ms | 0.928 ms | 1.42× | 617,480 → 285,803 |
| Sink.Seq, 10,000 integers | 10.698 ms | 5.893 ms | 1.82× | 6,689,670 → 514,556 |
| Sink.Seq, 100 integers | 0.317 ms | 0.274 ms | 1.16× | 65,127 → 35,295 |
| Delimiter, 512 four-line paragraphs | 12.127 ms | 1.239 ms | 9.78× | 50,434 → 50,446 |
| Delimiter, 512 single-line paragraphs | 0.799 ms | 0.769 ms | 1.04× | 50,440 → 50,422 |

These are medians of seven rounds per variant on macOS x64 / .NET 10.0.14. Each round launches a fresh process per version and alternates their order across rounds. Each workload warms up with eight complete materializations, then times a group of complete graphs including materialization and result consumption. Allocations cover the process across graph executions, including actor dispatch. Times varied on the shared host. All seven paired rounds favored the candidate for each large workload. The single-line framing control favored it in four of seven. [Raw samples](graph/results.tsv)

## Changes measured

- **Sliding.** On the default one-element step, use `RemoveAt(0)` to retain an immutable window snapshot while reusing its unaffected tree nodes. The current `Drop(1).ToImmutableList()` enumerates and rebuilds the surviving window for each output. Previously emitted windows remain usable downstream. Both implementations use the original code for other step sizes. The larger window removes about 6.1 MB of allocations across 512 outputs. [Sliding stage](../../src/core/Akka.Streams/Implementation/Fusing/Ops.cs#L1850) · [Drop implementation](../../src/core/Akka/Util/Internal/Extensions.cs#L37) · [stage history, PR 2341](https://github.com/akkadotnet/akka.net/pull/2341)
- **Sink.Seq.** A private `ImmutableList<T>.Builder` per materialization can collect the values. Freeze it once when upstream completes, where the sink already publishes its result. The benchmark includes traversing the final collection to check every element's contribution. The existing failure and abrupt-termination paths complete the same promise. [SeqStage](../../src/core/Akka.Streams/Implementation/Sinks.cs#L618) · [SeqSinkSpec](../../src/core/Akka.Streams.Tests/Dsl/SeqSinkSpec.cs) · [stage history, PR 2341](https://github.com/akkadotnet/akka.net/pull/2341)
- **Framing.Delimiter.** After a full-pattern mismatch at a located first byte, resume at `possibleMatchPosition + 1`. The current increment moves one byte from the previous search origin, causing repeated scans across the same line. This preserves overlapping matches and leaves the incomplete-suffix branch in place for cross-chunk delimiters. The measured paragraphs have one or four 80-character lines, one paragraph per input chunk and a two-byte blank-line delimiter. Broader framing coverage belongs alongside the existing benchmark, whose one-byte delimiter cannot trigger this branch. [Framing parser](../../src/core/Akka.Streams/Dsl/Framing.cs#L391) · [existing benchmark](../../src/benchmark/Akka.Benchmarks/Streams/FramingBenchmarks.cs#L65) · [framing benchmark PR 8202](https://github.com/akkadotnet/akka.net/pull/8202) · [sequence migration PR 8132](https://github.com/akkadotnet/akka.net/pull/8132)
- **FilePublisher.** An actor-owned queue replaces immutable-tree updates in an extracted read-ahead/drain loop. Reading a warm 4 MiB + 23-byte file with 8 KiB chunks, the median went from 1.909 to 1.732 ms, and from 4.44 to 4.22 MB allocated. File reads and copying the chunks into independently owned arrays dominate the allocation total. Demand was unlimited and the test omitted actor delivery, cancellation and real disk latency. This result gives the file queue lower priority. The earlier FileSourceSpec performance fix changed test-data generation. [FilePublisher](../../src/core/Akka.Streams/Implementation/IO/FilePublisher.cs#L162) · [file source test fix, PR 7850](https://github.com/akkadotnet/akka.net/pull/7850) · [kernel samples](kernels/results.tsv)

## Reproduction

Run these commands from the repository root with the pinned .NET SDK. The graph driver uses Git and Python 3.12+. It writes the builds to a temporary directory and prints the sample table to stdout. An offline NuGet feed can be supplied through `REVIEW_NUGET_SOURCE`.

```sh
python3 performance-review/streams/graph/run.py
dotnet run -c Release --project performance-review/streams/kernels/Bench.csproj
```

The kernels time the individual collection and scanning operations and the file reader. They alternate baseline and candidate within each of nine warmed rounds. Their allocation counter is thread-local. The graph rows above give the application-facing cost for the three operator changes. [Graph workloads](graph/Program.cs) · [exact candidate edits](graph/run.py) · [isolated workloads](kernels/Program.cs)

The default graph run recreates the original three experimental edits. To compare the checkout's `Framing.cs`, `Ops.cs` and `Sinks.cs` against the pinned baseline, use `--current`. Both builds use the same remaining files from the pinned commit. Use `--build-only` to prepare the two graph probes for a coordinated run.

```sh
python3 performance-review/streams/graph/run.py --current
python3 performance-review/streams/graph/run.py --current --build-only /tmp/akka-graph-ab
```

The second command writes `baseline/GraphProbe.dll` and `current/GraphProbe.dll` under the chosen directory. Each probe accepts a variant label and round number, warms each workload and prints one row per graph. Alternate the process order across rounds.

```sh
dotnet /tmp/akka-graph-ab/baseline/GraphProbe.dll baseline 1
dotnet /tmp/akka-graph-ab/current/GraphProbe.dll current 1
dotnet /tmp/akka-graph-ab/current/GraphProbe.dll current 2
dotnet /tmp/akka-graph-ab/baseline/GraphProbe.dll baseline 2
```
