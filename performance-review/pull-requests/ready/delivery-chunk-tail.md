## Change

After sending or persisting one chunk, the producer rebuilds the remaining immutable list through enumeration. Remove the head of the existing list at the four advancement sites. This shares the remaining tree while keeping the sequence number and retry handling in their current paths.

## Measurements

With local controllers and 256 × 1 KiB chunks, delivery fell from 3.14 to 1.12 ms per message. The reverse-order process pair measured 3.11 to 1.05 ms. Allocation fell from about 2.93 MB to 1.42 MB per message. At one chunk the first pair was effectively flat. Measurements used Release .NET 10 x64 against `33d9226f` and include payload verification.

## Verification

The durable recovery theory checks the first and last flags, sequence numbers and bytes after a partially stored message. The timing uses non-durable local controllers. [Issue #7734](https://github.com/akkadotnet/akka.net/issues/7734) describes a sharding burst workload.

```sh
dotnet test src/core/Akka.Tests/Akka.Tests.csproj -c Release --filter 'FullyQualifiedName~Akka.Tests.Delivery'
dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --filter '*ChunkedDeliveryBenchmarks.Deliver'
```
