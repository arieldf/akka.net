## Change

When `Sliding` advances by one, the stage rebuilds its immutable list from the entire remaining sequence. Removing the first element from the existing list shares the rest of the immutable tree. Previously emitted windows remain safe for downstream consumers to retain.

## Measurements

On .NET 10 x64, materializing 512 windows of width 256 fell from 10.11 to 1.28 ms and from 6.71 MB to 0.56 MB per graph. The width-16 control fell from 1.14 to 0.85 ms. These are medians of seven alternating process pairs against `33d9226f`.

## Verification

The theory retains emitted windows and checks contents after later advances, including a window of one and a source shorter than the window. The existing suite exercises other step sizes. Related stream materialization benchmark work is tracked in [#3607](https://github.com/akkadotnet/akka.net/pull/3607).

```sh
dotnet test src/core/Akka.Streams.Tests/Akka.Streams.Tests.csproj -c Release --filter 'FullyQualifiedName~FlowSlidingSpec'
dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --filter '*Sliding_Overlapping_Windows_Throughput'
```
