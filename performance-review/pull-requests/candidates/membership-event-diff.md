# Skip the membership event diff when gossip shares its member set

Return the empty event list from `ClusterEvent.DiffMemberEvents` when the old and new membership states reference the same immutable member set. Separate sets still go through status and incarnation comparisons. [Member diff](../../../src/core/Akka.Cluster/ClusterEvent.cs#L867)

For a 128-member seen-only update, the baseline spent 60.5 µs and allocated 39,603 B to produce no member events. The candidate allocated zero bytes. Its timing was at the benchmark's overhead-subtraction floor. Run `dotnet run -c Release --project performance-review/distributed/Dist.csproj -- --filter '*MemberDiff*'`. This measures the diff inside gossip publication. [Benchmark summary](../../distributed/summary.md) · [Raw samples](../../distributed/samples.csv)

Exercise a seen-only update, a status or up-number change, and an old UID replaced by a new UID at the same address. Assert that subscribers receive the removal first. Issue #8993 and PR #9000 explain why event ordering matters. [Domain event tests](../../../src/core/Akka.Cluster.Tests/ClusterDomainEventSpec.cs) · [Issue #8993](https://github.com/akkadotnet/akka.net/issues/8993) · [PR #9000](https://github.com/akkadotnet/akka.net/pull/9000)
