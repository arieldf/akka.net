# Core benchmark reproduction

From the repository root, run the commands below with Python 3.12+ and the SDK from `global.json`. The default compares the original review commit `33d9226f02982fad4faafcc9002b14b0ff406a9c` with a copy of that commit containing the four proposed changes.

```sh
work=$(mktemp -d)
python3 performance-review/core/prepare.py . "$work"
for build in before after
do
    dotnet "$work/$build/Runner/bin/Release/net10.0/Runner.dll" --filter '*' --artifacts "$work/results-$build"
done
python3 performance-review/core/results.py "$work/results-before" "$work/results-after"
```

To measure edits in the current checkout, choose a fresh directory and run `python3 performance-review/core/prepare.py . "$work" --working-tree`. The baseline still comes from the original commit, including its build properties. The candidate copies the working tree's Akka sources and build properties. In either mode an optional third positional argument supplies a NuGet source, for example `"$HOME/.nuget/packages"` for a populated offline cache.

`ChunkDelivery`, `WildcardDelivery`, `StableRouting` and `ConfigLookup` exercise the built Akka assemblies. Actor-system startup takes place outside measured operations. `ChunkDrain` is a separate algorithm benchmark that always compares the two hard-coded collection operations. When validating a production change, filter to the relevant assembly workloads, for example `--filter '*ChunkDelivery*'`.

The benchmark uses BenchmarkDotNet 0.15.8, Release, one process per variant, four warmups and eight measured iterations per case. The CSV retains the per-iteration results that BenchmarkDotNet included in each case's statistics. Values are nanoseconds and allocated bytes per operation. Normal OS scheduling priority was used on this shared machine.

| Benchmark | Timed operation and checks |
|---|---|
| ChunkDelivery | Send one byte array across a local producer and consumer controller with 1 KiB chunking. The consumer confirms to its controller, and the harness verifies every payload byte. Each operation waits for its delivery. No network or durable store is involved. |
| ChunkDrain | Consume an immutable list of sequenced messages in order, validating every sequence number. Compares the four tail-removal sites' collection operation in isolation. |
| WildcardDelivery | Send through a local, prebuilt wildcard selection with exactly one matching child. Each batch completes when the child receives 128 messages. Time and bytes are reported per send. Regex options and pattern translation are shared with the original matcher. |
| StableRouting | Select a destination from a stable array using 128 string keys, checking stable results and multiple distinct destinations during setup. The modified branch checks array identity before calling sequence equality. |
| ConfigLookup | Read a single-literal value through the public GetString method with a three-component path on an already parsed config. Setup validates the value. The fast path retains trimming, normalization of literal null, and the existing general concatenation path. |

A targeted correctness suite for a production patch should include chunked durable recovery, culture-sensitive wildcard matching, empty child collections, path fan-out, routee replacements and config substitutions. The results here apply to the workload sizes and runtime listed.

## Locations and related work

| Finding | Small change evaluated | Adjacent upstream work |
|---|---|---|
| Reliable delivery | In `ProducerControllerImpl.cs` at lines 295, 322, 686 and 791, replace reconstruction of every remaining immutable list with `RemoveAt(0)`. Each immutable tail shares most of its tree with its predecessor. Costs rise most sharply with many chunks per message. | [Original chunking implementation](https://github.com/akkadotnet/akka.net/pull/6720), [chunk boundary fix](https://github.com/akkadotnet/akka.net/pull/6755) |
| Wildcard actor selection | In `ActorSelection.cs` at line 249, construct the matcher on the first child and reuse it for the remaining siblings in this traversal. Preserve pattern translation, regex options, current culture and empty-child behavior. | [Matching rules](https://github.com/akkadotnet/akka.net/issues/3128), [wildcard fan-out and dead letters](https://github.com/akkadotnet/akka.net/pull/3466) |
| Consistent hash routing | At `ConsistentHashRouter.cs` line 176, return the cached ring when the routee array is the same instance. `Router.Route` passes its stored array; the original content comparison still handles replacement arrays. | [Ring hash width proposal](https://github.com/akkadotnet/akka.net/issues/8295) |
| Configuration | At `HoconValue.cs` line 162, read the sole string element directly. Workload impact depends on how often callers read values after startup. | [Reintroduction of built-in HOCON](https://github.com/akkadotnet/akka.net/pull/4299), [HOCON interface proof of concept](https://github.com/akkadotnet/akka.net/pull/5710) |

## Measured results

The recorded runs used .NET 10.0.14 x64 on macOS 26.2 with SDK 10.0.403, against commit `33d9226f0`. We ran the full 13-case suite baseline then candidate, and repeated it in reverse order. The ranges below span the two pairs' ratios of BenchmarkDotNet means. The raw means, medians, allocations and iteration results are in [results.csv](results.csv).

| Workload | Speedup across both pairs | Allocation, first pair |
|---|---:|---:|
| Local reliable delivery, 256 × 1 KiB chunks | 2.72–2.97× | 2,929,345 → 1,416,303 B/message |
| Local reliable delivery, 32 × 1 KiB chunks | 1.37–1.46× | 179,990 → 159,458 B/message |
| Isolated list drain, 256 chunks | 57.09–58.11× | 1,585,201 → 64,586 B/list |
| Local wildcard selection, 128 siblings | 10.15–11.45× | 436,062 → 4,253 B/send |
| Local wildcard selection, 16 siblings | 4.18–4.25× | 55,244 → 4,252 B/send |
| Select among 512 stable routees | 14.72–18.42× | 32 → 32 B/selection |
| Select among 64 stable routees | 4.06–4.25× | 32 → 32 B/selection |
| Single-literal config read | 1.17–1.28× | 240 → 168 B/read |

At the smallest sizes, actor scheduling and other work dominated. One-child wildcard selects were 4% and 30% slower across the two runs. Four-routee selection and single-chunk delivery changed direction across runs. For workloads dominated by one child, profile the lazy matcher before shipping. A deployment that reads config only at startup has little to gain from the HOCON change.
