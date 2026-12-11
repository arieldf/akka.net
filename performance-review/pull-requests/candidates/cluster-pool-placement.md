# Count routees by node once during large cluster pool placement

**Hold pending size data.** `ClusterRouterPoolActor.SelectDeploymentTarget` scans every routee for each eligible node. A tally keyed by each routee's normalized full address can supply the current per-node counts in one pass. This operation runs when placing or replenishing routees. [Pool placement](../../../src/core/Akka.Cluster/Routing/ClusterRoutingConfig.cs#L908)

At 64 nodes and 511 routees one placement fell from 213.38 to 48.42 µs and from 12,577 to 2,274 B. At four nodes and 31 routees it rose from 1.30 to 2.93 µs. Run `dotnet run -c Release --project performance-review/distributed/Dist.csproj -- --filter '*Placement*'`. The fixture exercises the placement calculation with one free slot. [Measurements](../../distributed/README.md) · [Raw samples](../../distributed/samples.csv)

Collect pool-size and replenishment-frequency data before selecting a threshold or pursuing a patch. Test ties in eligible-node order, local addresses, saturated totals and routees on ineligible nodes. PR #4272 addressed cluster router startup and eligibility. [PR #4272](https://github.com/akkadotnet/akka.net/pull/4272)
