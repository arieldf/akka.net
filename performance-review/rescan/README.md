# Four additional performance scans

**The strongest new runtime candidate is adaptive cluster routing.** Every message compares the cached routees with a newly allocated immutable array. Across two processes with 64 stable routees, reusing the calculated weights reduced route selection from 12.21–13.25 µs to 0.101–0.105 µs and eliminated 10,160 B per selection. Changing routees on every call gave mixed timing results. The candidate compares routee references inside an owned snapshot and preserves fresh weight calculation for user-defined metrics selectors. [Adaptive workload and results](distributed/README.md)

The four passes produced nine additional benchmarked candidates. Adaptive routing and `GCounter` have since been implemented in the working tree. The table below records the prototype measurements used to prioritize them. [Production validation for adaptive routing and GCounter](../validation/cluster.md) · [Validation of the four earlier patches](../validation/README.md)

## Priorities

| Candidate | Measured effect | Decision |
|---|---|---|
| Adaptive load-balancing router | Stable 64-routee selection was 121–126× faster. Changing all routees each call was 4% slower in one process and 4% faster in the other. | First choice for applications using the adaptive router. Exercise concurrent route and metrics updates in the module suite before shipping. [Distributed review](distributed/README.md) |
| Distributed data GCounter | One local increment and delta reset fell from 11.0 to 0.62 µs at 128 historical contributors, and from 0.50 to 0.31 µs at one. | Carry the already-known total through local updates. This is a small private change with a gain at both ends of the measured range. [Distributed review](distributed/README.md) |
| In-memory persistence query buffer | Filling and draining a 100-event page one element at a time fell from 60.2 to 11.3 µs and from 84.8 KB to 67 B per page. Immediate single-event delivery saved 27 ns. | Worth pursuing for backlogged, demand-limited queries. Preserve FIFO, callback failure behavior and lifetime of retained queue capacity. [Storage review](storage/README.md) |
| Bulk reminder cancellation | Key-only SQLite selection plus the existing update took 5.48 ms versus 18.34 ms for 1,000 rows with 4 KiB payloads. Ten 128-byte rows saved 19.5 µs. | Small provider query change for reminder-heavy workloads. Preserve ordered distinct keys, eligibility and mutation conditions. PostgreSQL and SQL Server need provider-specific measurements. [Storage review](storage/README.md) |
| Hosting configuration conversion | Visiting each section's children once reduced conversion of 150 service sections from 20.75 to 8.93 ms and saved 837 KB. | Localized startup improvement. The provider and size of the hierarchy determine the payoff. [Streams and hosting review](streams-hosting/README.md) |
| Cluster metrics merge | Two six-metric snapshots merged in 2.43 µs versus 5.50 µs. Two custom 128-metric snapshots took 57.8 µs versus 1.04 ms. | Use existing hashed name lookup. Default collection is small and periodic. Large custom collectors gain more. [Distributed review](distributed/README.md) |
| JSON object framing | One approximately 4 KiB object fell from 50.4 to 35.1 µs for string input, and from 49.3 to 39.6 µs for numeric input. Allocations were equal. | Candidate for CPU-heavy JSON framing. Extend the existing graph benchmark to quantify the change with fragmented transport input. [Streams and hosting review](streams-hosting/README.md) |
| TestKit virtual scheduler | Advancing before the first of 1,024 timers took 29 ns versus 14.7 µs and eliminated 8,544 B. Scheduling and draining everything improved 7% on mean, with overlapping samples. | Useful for virtual-time-heavy tests. Production uses a different scheduler. [Runtime review](runtime/README.md) |
| DNS cache | Inserting 1,024 distinct hosts fell from 17.91 to 1.16 ms, while a subsequent batch of 1,024 cache hits rose from 107 to 162 µs. | Hold for a measured workload. In this fill-then-read fixture, approximately 303 hits per inserted host erase the write-time saving. [Runtime review](runtime/README.md) |

## Coverage

The inventory contains all 171 C# and F# project paths tracked at `33d9226f0`. Each project has a primary pass and a role. The source passes concentrated on library implementations and their callers. Tests, examples, benchmarks and validation apps provided workloads and compatibility context. Project coverage counts inventory entries. [Complete project inventory](project-coverage.csv)

| Additional pass | Projects | Areas covered |
|---|---:|---|
| [Actor runtime and core services](runtime/README.md) | 17 | Actor lifecycle, dispatch, routing, virtual and production schedulers, DNS, TCP/UDP, F#, coordination, discovery, TestKit, configuration and logging |
| [Distributed runtime and serialization](distributed/README.md) | 35 | Classic remoting, DotNetty, Artery, cluster membership, sharding and tools, metrics routing and gossip, distributed data, LightningDB, serializers and source generators |
| [Persistence and reminders](storage/README.md) | 26 | Journals, snapshots, query publishers, F# persistence, embedded SQLite, reminder scheduling and storage across in-memory, SQLite, PostgreSQL and SQL Server |
| [Streams, hosting and tooling](streams-hosting/README.md) | 93 | Stream stages, fusing, I/O, hubs and probes, hosting and DI, multi-node adapters, benchmark tooling, examples, build pipelines and AOT validation |

## Evidence and overlap

The review checked 353 open issues and 72 open PRs in `akkadotnet/akka.net`, followed by all-state searches for the new candidate methods, types and workloads. No direct active implementation surfaced for the nine new candidates. Each pass links related work and explains its relevance. The earlier classic remoting payload change overlaps an open PR, and the framing benchmark can be extended in the existing suite. [Tracker review](../tracker.md) · [Classic remoting PR #8223](https://github.com/akkadotnet/akka.net/pull/8223) · [Framing benchmarks PR #8202](https://github.com/akkadotnet/akka.net/pull/8202)

All timings used Release builds on a shared macOS x64 host with .NET 10.0.14. Our timed workloads ran serially. The runtime, distributed and Streams/hosting experiments used BenchmarkDotNet, while the storage fixture used nine alternating measured pairs per case. The linked reports specify operation boundaries, semantic checks and allocation scope. All results are local measurements. Network latency, database disk commits, production traffic mix and whole-application throughput require a representative deployment.
