## Change

A seen-only gossip update creates a new state and keeps the immutable member set. Skip member comparisons and event-list construction when the two states hold the same set. Distinct sets retain the existing status, up-number and UID comparisons, including removal before addition when a node rejoins.

## Measurements

A seen-only update with 128 members allocated 39,602 → 0 B per membership-event diff in the first pair and 39,602 → 0 B in the second. The baseline took 41.20 µs and 40.01 µs. The patched fast path is short enough for per-call timing to be sensitive to benchmark overhead. Equivalent replacement sets and a member leaving exercise the full comparison.

When measured after the seen-only case, the 128-member distinct-set workloads took 7–13% longer. In fresh processes measuring just distinct sets with a longer warmup, equivalent sets took 42.49 → 41.95 µs and 42.08 → 42.37 µs. One member leaving took 44.03 → 42.49 µs and 42.48 → 42.62 µs. Equivalent eight-member sets remained 2–8% slower in the isolated run. The allocation saving applies to updates sharing the immutable member set.

## Verification

62 focused tests passed in Release. Tests cover seen-only updates, changes to an up number without a status change, and ordering when the old incarnation is removed and the new one joins. [Event ordering issue #8993](https://github.com/akkadotnet/akka.net/issues/8993) · [Ordering fix #9000](https://github.com/akkadotnet/akka.net/pull/9000)

```sh
dotnet test src/core/Akka.Cluster.Tests/Akka.Cluster.Tests.csproj -c Release --filter 'FullyQualifiedName~ClusterDomainEventSpec|FullyQualifiedName~ClusterDomainEventPublisherSpec|FullyQualifiedName~GossipSpec'
dotnet run -c Release --project src/benchmark/Akka.Cluster.Benchmarks -- --filter '*MembershipEventDiffBenchmarks.*'
```
