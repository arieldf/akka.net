## Change

The default router reuses a routee array between membership changes. An identity check lets consistent hashing return its cached ring immediately. A different array still receives the existing element comparison. A changed membership builds a fresh ring, and the current selection uses that ring even if another thread updates the cache first.

## Measurements

Selecting a destination among 512 stable routees took 1.22 µs → 65.29 ns in the first pair and 1.18 µs → 66.10 ns in reverse process order. Four stable routees took 59.77 ns → 43.23 ns in the first pair and 53.10 ns → 44.14 ns in reverse process order. The fixture rotates 128 precomputed string keys. It separately checks equal replacement arrays and alternating memberships that rebuild the ring.

All stable-array selections allocated 32 B on both builds. A distinct but equal four-routee array cost 52.87 → 75.28 ns and 50.37 → 77.28 ns when measured after the stable case. In fresh processes running only equivalent arrays with a longer warmup, it took 54.2 → 49.5 ns and 50.3 → 51.3 ns. The isolated 64- and 512-routee comparisons stayed within 3% of baseline. Applications passing a fresh array to every selection have a different workload from a stable router.

## Verification

24 focused tests passed in Release. The new tests exercise an equal replacement array edited before its next selection and concurrent ring replacements. The related upstream proposal changes the ring’s hash width. [Hash width issue #8295](https://github.com/akkadotnet/akka.net/issues/8295) · [Earlier ring memory fix #8324](https://github.com/akkadotnet/akka.net/pull/8324)

```sh
dotnet test src/core/Akka.Tests/Akka.Tests.csproj -c Release --filter 'FullyQualifiedName~ConsistentHashingRoutingLogicSpec|FullyQualifiedName~ConsistentHashingRouterSpec|FullyQualifiedName~ConsistentHashSpec'
dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --filter '*ConsistentHashRoutingBenchmarks*'
```
