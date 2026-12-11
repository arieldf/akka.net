## Change

A local increment and subsequent delta reset each sum all node components to rebuild a total that is already known. Carry the previous total through reset and add the local increment with unsigned wraparound. Externally supplied state and divergent merges continue to derive their totals from their own component maps.

## Measurements

On .NET 10 x64, a local increment and reset with 128 historical contributors fell from 8.59 to 0.53 µs. A reverse-order process pair measured 8.95 to 0.54 µs. A single contributor improved from 468 to 304 ns and from 478 to 299 ns. Each measured operation saved 304 B against `33d9226f`. The workload measures local CRDT operations.

## Verification

Tests cover total and component overflow, the accumulated delta, reset, ancestor fast-forward and divergent merges. Wire readers still enter through the state constructor. Recent counter equality and hashing work is in [#9227](https://github.com/akkadotnet/akka.net/pull/9227).

```sh
dotnet test src/contrib/cluster/Akka.DistributedData.Tests/Akka.DistributedData.Tests.csproj -c Release --filter 'FullyQualifiedName~GCounterSpec|FullyQualifiedName~PNCounterSpec'
dotnet run -c Release --project src/benchmark/Akka.Cluster.Benchmarks -- --filter '*GCounterBenchmarks.IncrementAndResetDelta'
```
