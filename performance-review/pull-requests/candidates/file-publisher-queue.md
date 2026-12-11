# Evaluate an actor-owned FIFO in FilePublisher

**Hold for a full streaming measurement.** The prototype replaces immutable-list updates to `_availableChunks` in `FilePublisher.ReadAhead` and `SignalOnNexts` with enqueue and dequeue operations on an actor-owned queue. Each emitted chunk still owns its bytes. [File source](../../../src/core/Akka.Streams/Implementation/IO/FilePublisher.cs#L158)

The warm-file loop `file-publisher-4MiB-8KiB` fell from 1.91 to 1.73 ms and from 4.44 to 4.22 MB per file. The input was 4 MiB plus 23 bytes and demand was unlimited. Run `dotnet run -c Release --project performance-review/streams/kernels/Bench.csproj` and select this case from its output. Actual downstream scheduling, cancellation and disk latency were outside the loop. [Scope](../../streams/README.md) · [Raw samples](../../streams/kernels/results.tsv)

Measure `FileIO.FromFile` through a materialized graph under both bounded and unlimited demand. Check chunk order, the final short read, cancellation and completion. PR #5449 concerns the file writer, while PR #7850 changed file-source test-data generation. [File source tests](../../../src/core/Akka.Streams.Tests/IO/FileSourceSpec.cs) · [PR #5449](https://github.com/akkadotnet/akka.net/pull/5449) · [PR #7850](https://github.com/akkadotnet/akka.net/pull/7850)
