# Reuse the consistent hash ring for the same routee array

Add an identity check before the existing `SequenceEqual` in `ConsistentHashingRoutingLogic.Select`. Keep the current comparison, ring construction and atomic publication for replacement arrays. This change targets consistent hashing. The adaptive metrics router has a separate cache and finding. [Routing logic](../../../src/core/Akka/Routing/ConsistentHashRouter.cs#L176)

With 512 stable routees, the measured selection was 14.7–18.4× faster across two pairs. At 64 routees it was 4.1–4.3× faster. Four routees gave mixed results. Allocation stayed at 32 B per selection. Run the paired core runners with `--filter '*StableRouting*'`. They rotate 128 string keys and measure the selection method. [Runner instructions](../../core/README.md) · [Raw results](../../core/results.csv)

Compare the selected routee for an identical array, an equivalent replacement, an edited array and a changed routee set. Include concurrent selections during ring replacement. Issue #8295 proposes wider hashes and PR #8324 fixed ring memory use. [Routing tests](../../../src/core/Akka.Tests/Routing/ConsistentHashingRouterSpec.cs) · [Issue #8295](https://github.com/akkadotnet/akka.net/issues/8295) · [PR #8324](https://github.com/akkadotnet/akka.net/pull/8324)
