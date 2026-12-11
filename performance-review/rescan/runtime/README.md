# Core runtime and TestKit rescan

The pass reviewed selected entry points in the core runtime at `33d9226f02982fad4faafcc9002b14b0ff406a9c`. Two new candidates reached measurement. The harness compares the actual Akka and Akka.TestKit baseline classes with copies of those same sources containing the proposed edits. The script writes the copies under `obj/` and leaves the library sources alone. [Candidate edits](candidates.py) · [Benchmarks and behavior checks](Program.cs)

## Measured results

The table uses BenchmarkDotNet means from the coordinated seven-iteration Release run. Each DNS operation processes the whole batch. Each idle advance moves the clock by one tick. Each full drain includes creating the scheduler, queuing and delivering every callback. [Measurements and individual samples](results.csv)

| Operation | Entries | Current | Candidate | Current → candidate allocation |
| --- | ---: | ---: | ---: | ---: |
| DNS fill from empty | 16 | 9.43 µs | 8.15 µs | 19,496 → 10,288 B |
| DNS fill from empty | 1,024 | 17.91 ms | 1.16 ms | 42,304,865 → 1,337,285 B |
| DNS cached hits | 16 | 1.54 µs | 1.53 µs | 0 → 0 B |
| DNS cached hits | 1,024 | 106.98 µs | 162.16 µs | 3 → 4 B |
| Virtual advance with only future buckets | 16 | 508 ns | 33.4 ns | 480 → 0 B |
| Virtual advance with only future buckets | 1,024 | 14.70 µs | 29.3 ns | 8,544 → 0 B |
| Schedule and fully drain | 16 | 8.26 µs | 7.79 µs | 21,123 → 20,531 B |
| Schedule and fully drain | 1,024 | 672 µs | 625 µs | 1,349,827 → 1,333,677 B |

**DNS has a workload-dependent tradeoff.** The 1,024-entry fill saves 16.74 ms and 40.97 MB of allocation, while reading the 1,024 cached hosts takes 51.6% longer. For a workload that fills once from empty, then serves uniformly distributed hits at full size, the candidate saves an average 16.35 µs per inserted hostname and costs an additional 53.89 ns per hit. The time saving runs out after about 310,700 hits per complete fill, or 303 hits per inserted hostname (about 99.67% hits). A long-lived cache that mostly serves hits could lose time with this change. The model excludes steady-state replacement writes and cleanup. The 16-entry run showed overlapping hit times. [Samples](results.csv)

**The TestKit gain comes from skipping idle scans.** At 16 and 1,024 future buckets, idle advances took 15.2× and 501× less time, respectively, and allocated zero bytes. The schedule-and-drain cases ran 5.7% and 7.0% faster on mean, with overlapping sample ranges. This supports the change for tests with lots of incremental advances before deadlines. It provides little evidence for a large improvement in tests that immediately deliver all scheduled work. [Samples](results.csv)

## DNS cache

The default resolver checks the cache before querying the operating system. Each successful lookup that misses the cache puts a result in it. Each put clones both the entire hostname dictionary and the expiry set, including when another writer wins and the CAS retries. The published snapshots let readers proceed concurrently. The candidate keeps the publication and expiration logic and switches the two snapshot indexes to persistent collections. An update then copies the changed tree paths. The default positive TTL is 30 seconds and the default sweep interval is 120 seconds. [Resolver](../../../src/core/Akka/IO/InetAddressDnsResolver.cs#L45) · [Cache update and cleanup](../../../src/core/Akka/IO/SimpleDnsCache.cs#L107) · [Defaults](../../../src/core/Akka/Configuration/akka.conf#L917)

`DnsFill` inserts 16 or 1,024 distinct prebuilt answers into a fresh cache. `DnsHits` reads every hostname once from a populated cache of the same size. Both benchmarks use the normal clock. The read control matters because an immutable dictionary has a different lookup cost. A deployment's cache cardinality, reads per write and lookup latency determine the payoff. The cases measure local collection work and exclude OS resolution, network latency, concurrent writer throughput, and the cost of a mass expiration.

Behavior checks exercise equal expiry timestamps, the TTL boundary, renewal before expiry, partial and full cleanup, and concurrent puts for distinct names. Reading after rolling the fake clock back makes a retained expired entry detectable. The merged changes cover both preserving the immutability of published snapshots and keeping refreshed entries during cleanup. Searches for `SimpleDnsCache` and the open-item inventory did not identify an existing proposal for structural sharing on write. [Issue #1226](https://github.com/akkadotnet/akka.net/issues/1226) · [PR #1231](https://github.com/akkadotnet/akka.net/pull/1231) · [PR #4081](https://github.com/akkadotnet/akka.net/pull/4081) · [PR #9206](https://github.com/akkadotnet/akka.net/pull/9206) · [Existing tests](../../../src/core/Akka.Tests/IO/SimpleDnsCacheSpec.cs)

## TestKit virtual scheduler

Every `Advance` takes a snapshot of all scheduled bucket keys and finds and sorts the keys due at the new time. A test moving time in small increments can keep revisiting the same future buckets. The candidate tracks a lower bound for the earliest due tick under the existing reentrant lock. An advance before that bound updates virtual time and returns immediately. When a scan runs, it refreshes the bound and sorts the due keys. A claimed key can leave the bound temporarily stale, allowing an extra scan. A newly scheduled earlier key always lowers the bound. [Advance](../../../src/core/Akka.TestKit/TestScheduler.cs#L55) · [Schedule](../../../src/core/Akka.TestKit/TestScheduler.cs#L113)

`TestClockIdle` advances by one tick with 16 or 1,024 distinct future buckets. `TestClockDrain` constructs the scheduler, schedules the same number of distinct callbacks in reverse due-time order and delivers all of them. The latter includes setup, callback execution and cancellation checks performed by the scheduler. Production uses the separate wheel scheduler. The potential benefit applies to tests that drive virtual time. [Production scheduler](../../../src/core/Akka/Actor/Scheduler/HashedWheelTimerScheduler.cs#L177)

Behavior checks exercise earliest-first dispatch, FIFO within a bucket, a callback that schedules immediate work and enters `Advance` again, periodic rescheduling, and a throwing callback with other pending buckets. The merged thread-safety fix introduced the current gate. Open issues track monotonic clock behavior and canceled-item inspection. The cached search for `"TestScheduler" Advance` and the open-item inventory contained no duplicate optimization. [PR #8996](https://github.com/akkadotnet/akka.net/pull/8996) · [Issue #2870](https://github.com/akkadotnet/akka.net/issues/2870) · [Issue #1421](https://github.com/akkadotnet/akka.net/issues/1421) · [Existing tests](../../../src/core/Akka.TestKit.Tests/TestSchedulerTests.cs)

## Other paths inspected

| Subsystem | Checks and disposition |
| --- | --- |
| TCP, UDP and connected UDP | TCP buffers pre-registration writes across transport ownership changes. UDP copies a received socket payload before returning the event args to the pool. The superficially unnecessary sent-message copy has no producer in the current send paths, which call synchronous span-based socket writes. The socket completion factory emits receives. [TCP](../../../src/core/Akka/IO/TcpConnection.cs#L1283) · [UDP completion](../../../src/core/Akka/IO/Udp.cs#L534) · [UDP send](../../../src/core/Akka/IO/WithUdpSend.cs#L115) · [Connected UDP send](../../../src/core/Akka/IO/UdpConnection.cs#L192) · [PR #9229](https://github.com/akkadotnet/akka.net/pull/9229) |
| Mailbox, priorities and production timers | Priority-queue `Count()` reads the backing list's count. Dispatch takes messages from the queue until its throughput limit. The wheel selects a bucket per tick. Dispatcher scheduling already has an open experiment. [Priority queue](../../../src/core/Akka/Util/ListPriorityQueue.cs#L100) · [Mailbox](../../../src/core/Akka/Dispatch/Mailbox.cs#L411) · [PR #9068](https://github.com/akkadotnet/akka.net/pull/9068) |
| Actors, lifecycle and routing | Child paths have indexed lookups and function refs use immutable publication. Selection traversal also handles publicly exposed mutable path arrays. Reusing those arrays directly would alter snapshot behavior. Router removals scan affected routees, generally a single item for the explicit remove operation. Pool resize frequency and group size determine the cost. [Child references](../../../src/core/Akka/Actor/ActorCell.Children.cs#L37) · [Selections](../../../src/core/Akka/Actor/ActorSelection.cs#L183) · [Routee removal](../../../src/core/Akka/Routing/RoutedActorCell.cs#L94) |
| Configuration, events and logging | Inspected dotted path resolution, cached typed event subscriber lists and message template parsing. Template caching and the event publication cache already serve steady-state traffic. HOCON literal lookup was in the previous review. [Config](../../../src/core/Akka/Configuration/Config.cs#L101) · [Event bus](../../../src/core/Akka/Event/EventBus.cs#L179) · [Templates](../../../src/core/Akka/Event/MessageTemplateParser.cs#L158) |
| Serialization and F# | Runtime serializer dispatch caches exact-type bindings. V2 uses pooled buffers and already has code to compute encoded sizes. Reviewed the incremental generator's collection stages and the F# serializer/spawn and supervision adapters. The F# decider surrogate creates a serializer during serialization of a supervision configuration. Its frequency in a real workload is unknown. [Serializer lookup](../../../src/core/Akka/Serialization/Serialization.cs#L1194) · [V2 buffer](../../../src/core/Akka.Serialization.V2/AkkaSerializer.cs#L346) · [Generator](../../../src/core/Akka.Serialization.V2.Generators/AkkaSerializerGenerator.cs#L170) · [F#](../../../src/core/Akka.FSharp/FsApi.fs#L439) |
| Delivery, patterns and TestKit probes | Reliable delivery was already benchmarked for chunk consumption. Reviewed acknowledgment filters, retry/backoff boundaries and the channel-backed test probe receive path. Changes to retry timing or probe waiting require preserving cancellation and test semantics. [Acknowledgment](../../../src/core/Akka/Delivery/Internal/ProducerControllerImpl.cs#L437) · [Retry](../../../src/core/Akka/Pattern/RetrySupport.cs#L48) · [Probe receive](../../../src/core/Akka.TestKit/TestKitBase_Receive.cs#L256) |
| Coordination and discovery | Lease instances are cached by key. The configured discovery provider indexes resolved services. Aggregate discovery tries methods in configured order and returns on the first result, so parallelizing requests would change provider behavior. [Lease provider](../../../src/core/Akka.Coordination/LeaseProvider.cs#L125) · [Config discovery](../../../src/core/Akka.Discovery/Config/ConfigServiceDiscovery.cs#L142) · [Aggregate discovery](../../../src/core/Akka.Discovery/Aggregate/AggregateServiceDiscovery.cs#L66) |

This pass sampled production entry points and their related tests. Runtime tracing of live workloads, end-to-end network benchmarks, F# spawn-time profiles, Roslyn incremental build timings, and full framework/OS matrices remain outside its measured coverage. The cross-check used the local git history, the 425-item upstream open snapshot and targeted historical issue/PR searches from December 11, 2026.

## Reproduction

Run from the repository root with Python 3 and the repository SDK. `--check` runs the semantic fixtures alone. Omitting `--quick` enables three warmups and seven timed iterations with a target of 150 ms each. Normal output includes mean, error and allocated bytes per operation.

```shell
dotnet build -c Release performance-review/rescan/runtime/Runtime.csproj --disable-build-servers -m:1
dotnet performance-review/rescan/runtime/bin/Release/net10.0/Akka.Benchmarks.dll --check
dotnet performance-review/rescan/runtime/bin/Release/net10.0/Akka.Benchmarks.dll --filter '*' --artifacts performance-review/rescan/runtime/results
```
