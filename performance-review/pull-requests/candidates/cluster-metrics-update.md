# Look up overlapping cluster metric names in the existing sample set

Replace the cross product in `NodeMetrics.Update` with one lookup per latest metric in the current sample's immutable hash set. Combine older and newer values in the existing order, and retain one-sided keys. Metric equality and hashing are by name. [Sample merge](../../../src/contrib/cluster/Akka.Cluster.Metrics/Serialization/NodeMetrics.cs#L78)

At the built-in collector's six names, a fully overlapping node update fell from 5.50 to 2.43 µs. For two 128-name samples, it fell from 1.04 ms to 57.8 µs. The default collection interval is three seconds. This measures one node's merge and excludes sampling, transport and whole-gossip processing. Build the pinned distributed review runner and run it with `--filter '*MetricUpdates*'`. [Runner instructions](../../rescan/distributed/README.md) · [Raw results](../../rescan/distributed/results.csv)

Assert per-name values and moving averages for disjoint and partially overlapping sets, both time orders, tied timestamps and mismatched addresses. Issue #7574 concerns a public type reorganization. PR #9102 corrected collector smoothing. [Issue #7574](https://github.com/akkadotnet/akka.net/issues/7574) · [PR #9102](https://github.com/akkadotnet/akka.net/pull/9102)
