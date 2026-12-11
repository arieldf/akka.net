## Change

`Sink.Seq` currently creates a new immutable list for each input element. Use an `ImmutableList<T>.Builder` owned by the materialized stage and freeze it once on successful upstream completion. Each materialization publishes its own immutable result.

## Measurements

On .NET 10 x64, collecting 10,000 integers fell from 8.99 to 5.09 ms and from 6.69 MB to 0.51 MB per graph. At 100 integers the measured times were 0.287 and 0.221 ms. These are medians of seven alternating process pairs against `33d9226f`.

## Verification

The new test materializes one sink twice and verifies each result's contents and order. Existing coverage includes the empty stream and abrupt termination. Earlier completion scheduling work is in [#8167](https://github.com/akkadotnet/akka.net/pull/8167).

```sh
dotnet test src/core/Akka.Streams.Tests/Akka.Streams.Tests.csproj -c Release --filter 'FullyQualifiedName~SeqSinkSpec'
dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --filter '*Sink_Seq_Throughput'
```
