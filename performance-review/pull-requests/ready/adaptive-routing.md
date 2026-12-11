## Change

`AdaptiveLoadBalancingRoutingLogic.Select` compares a cached immutable array against a newly copied array, which misses even for stable routees. Check the ordered routee references against the owned snapshot, and reuse the weights for the built-in singleton selectors. Metrics events refresh those weights. Custom selectors can depend on external state and continue to calculate weights on every call.

## Measurements

On .NET 10 x64, a local pool of 64 stable routees delivered batches of 1,024 messages in 13.38 versus 0.56 µs per message. A reverse-order pair measured 13.63 versus 0.51 µs, a 24–27× throughput gain against `33d9226f`. Delivery waits for all recipients in the batch. Continuous replacement of four routees had a slow outlier in one short run. Longer warmup gave pair medians of 8.57 → 8.58 µs and 8.40 → 8.10 µs per selection.

## Verification

Tests exercise in-place replacement with equal wrappers, concurrent senders, metric changes and mutable custom selectors. All three roles in the existing cluster integration spec passed during validation. The original adaptive router implementation is in [#4126](https://github.com/akkadotnet/akka.net/pull/4126).

```sh
dotnet test src/contrib/cluster/Akka.Cluster.Metrics.Tests/Akka.Cluster.Metrics.Tests.csproj -c Release --filter 'FullyQualifiedName~AdaptiveLoadBalancingRoutingLogicSpec|FullyQualifiedName~WeightedRouteesSpec'
dotnet run -c Release --project src/benchmark/Akka.Cluster.Benchmarks -- --filter '*AdaptiveRoutingBenchmarks.Deliver'
```
