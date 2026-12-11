# Cache the log-level names used by the multi-node timeline collector

Build one case-insensitive lookup for `LogMessageInfo.TryParseLogLevel`. Both xUnit adapter versions compile the same collector source. Keep its current treatment of regex matches, including their brackets, so the change affects lookup cost without changing rendered output. [Collector](../../../src/core/Akka.MultiNode.TestAdapter/Internal/Sinks/TimelineLogCollectorActor.cs#L147) · [xUnit 2 source link](../../../src/core/Akka.MultiNode.TestAdapter.Xunit2/Akka.MultiNode.TestAdapter.Xunit2.csproj)

A real collector actor receiving 2,000 lines and replying to `GetLog` took 18.70 ms before and 11.65 ms after. Allocations fell from 8.53 to 5.44 MB. Run `python3 performance-review/multinode/run.py` to build the pinned variants and verify all rendered lines. Process piping and full CI duration are outside the fixture. [Workload](../../multinode/README.md) · [Raw samples](../../multinode/results.tsv)

Check mixed-case values, unknown levels and bracketed fields against the current parser. PR #9237 changes the upstream reader thread. Assess the remaining collector cost with that change before claiming a suite-wide improvement. [PR #9237](https://github.com/akkadotnet/akka.net/pull/9237) · [Log configuration issue #4215](https://github.com/akkadotnet/akka.net/issues/4215)
