## Change

A failed delimiter candidate currently advances the search cursor by one from its previous starting point. When the next candidate is far into the buffer, that searches the same bytes repeatedly. Resume one byte after the rejected candidate. Adjacent overlapping matches and partial matches across input chunks remain eligible.

## Measurements

On .NET 10 x64, a stream of 512 four-line paragraphs fell from 17.22 to 0.96 ms per graph. Allocation stayed near 50 KB. The single-line control took 0.76 and 0.65 ms respectively. These are medians of seven alternating process pairs against `33d9226f`. The new benchmark exercises three false prefixes at both 64 and 1,024 bytes per frame.

## Verification

The regression test splits an overlapping delimiter across chunks and verifies both emitted frames. The existing suite also covers truncation and maximum frame lengths. This extends the framing benchmark added in [#8202](https://github.com/akkadotnet/akka.net/pull/8202).

```sh
dotnet test src/core/Akka.Streams.Tests/Akka.Streams.Tests.csproj -c Release --filter 'FullyQualifiedName~FramingSpec'
dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --filter '*Delimiter_DecodeFalsePrefixes'
```
