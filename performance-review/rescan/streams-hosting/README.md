# Streams, hosting and tooling rescan

Two local edits reached comparative testing. The hosting result applies to configuration conversion during startup or reconfiguration. The JSON result applies to the byte scanner behind `JsonFraming.ObjectScanner`. [Raw BenchmarkDotNet iterations and allocations](results.csv)

| Workload | Current mean | Candidate mean | Managed bytes per operation |
|---|---:|---:|---:|
| Convert 5 nested service sections to HOCON | 224.5 µs | 53.5 µs | 78,040 → 47,825 |
| Convert 150 nested service sections to HOCON | 20.75 ms | 8.93 ms | 2,114,060 → 1,276,975 |
| Frame one object containing an approximately 4 KiB numeric array | 49.3 µs | 39.6 µs | 65 → 65 |
| Frame one object containing an approximately 4 KiB string | 50.4 µs | 35.1 µs | 65 → 65 |

**Hosting configuration.** Each recursive section enumerates `GetChildren()` to identify an array, again to identify an object, and potentially again to visit it. Reusing the first materialized children preserves numeric array sorting and the existing scalar-versus-object rule. The benchmark runs public `ToHocon` against a real in-memory configuration provider. It checks rendered HOCON for both variants, including dotted keys, a scalar with children and non-consecutive numeric keys. The five-section baseline ranged from 166–336 µs. The larger case was more stable and saved about 12 ms per conversion. Provider costs, configuration shape and the frequency of rebuilding the host determine the application-level benefit. Each snapshot represents one enumeration of that section, including when a provider reloads concurrently. [Adapter](../../../src/contrib/hosting/Akka.Hosting/Configuration/ConfigurationHoconAdapter.cs#L78) · [Existing hosting integration semantics](https://github.com/akkadotnet/Akka.Hosting#iconfiguration-to-hocon-adapter)

**JSON framing.** The candidate tests the scanner's string state before checking whitespace, and matches the four whitespace bytes directly. Each iteration instantiates the parser, offers a single contiguous object, and polls it. Setup verifies every output byte. These are combined edits. The improvement was 1.25× for numeric data and 1.44× for string data. Stream materialization, upstream chunk fragmentation and transport scheduling were outside this test. A patch can extend the existing multi-chunk public graph benchmark to cover both input types. [Parser](../../../src/core/Akka.Streams/Implementation/JsonObjectParser.cs#L193) · [Existing framing benchmark](../../../src/benchmark/Akka.Benchmarks/Streams/FramingBenchmarks.cs)

## Additional paths inspected

| Subsystem | Review outcome |
|---|---|
| Graph construction, fusing and execution | Traced graph materialization, per-run connection and stage state, and downstream demand into the interpreter. Reusing mutable state across materializations would couple independent stream runs. [GraphAssembly](../../../src/core/Akka.Streams/Implementation/Fusing/GraphAssembly.cs) · [Interpreter](../../../src/core/Akka.Streams/Implementation/Fusing/GraphInterpreter.cs) |
| DSL, fan-in, fan-out, hubs and TestKit | Reviewed partitioning, zip stages, publisher subscriber management, immutable outputs and probe consumption. Per-subscriber buffers and demand affect broadcast behavior. The initial review already measured sliding and sequence collection through materialized graphs. [DSL stages](../../../src/core/Akka.Streams/Dsl/Graph.cs) · [Subscriber management](../../../src/core/Akka.Streams/Implementation/SubscriberManagement.cs) · [StreamTestKit](../../../src/core/Akka.Streams.TestKit/StreamTestKit.cs) |
| I/O, backpressure and sliced byte sequences | Repeated segment concatenation can rebuild wrapper nodes under fragmentation. Emitted slices can share those nodes and retain their links. Mutating a shared tail would need an ownership and retention design. File reads, input streams and actor sinks also cross demand and lifetime boundaries. [BufferSegment](../../../src/core/Akka.Streams/Implementation/BufferSegment.cs) · [FilePublisher](../../../src/core/Akka.Streams/Implementation/IO/FilePublisher.cs) · [Actor sink](../../../src/core/Akka.Streams/Implementation/ActorRefBackpressureSinkStage.cs) |
| Hosting integrations and dependency injection | Reviewed registry lookup and waiters, dependency resolvers and scope creation. The registry has an extra dictionary probe in a synchronous lookup path. Configuration conversion offered a larger repeatable workload. A DI scope lasts for the actor instance and carries disposal semantics. [Registry](../../../src/contrib/hosting/Akka.Hosting/ActorRegistry.cs) · [Service provider](../../../src/contrib/dependencyinjection/Akka.DependencyInjection/ServiceProviderDependencyResolver.cs) |
| Multi-node test adapters, examples, build and AOT validation | Followed adapter log capture and considered file, console and transport boundaries. The previous pass already measured log-level parsing. Examples, build scripts, validation apps and existing benchmarks served as workloads or context. [Log collector](../../../src/core/Akka.MultiNode.TestAdapter/Internal/Sinks/TimelineLogCollectorActor.cs) · [Previous experiment](../../multinode/README.md) · [Build pipelines](../../../build-system) · [AOT apps](../../../src/aot) |

## Tracker check

The 425 open upstream issues and PRs plus targeted all-state searches yielded no direct match for these edits. `ConfigurationHoconAdapter` returned zero exact matches in the current repository. Hosting was imported from its standalone repository. `JsonObjectParser` returned four historical items, including the byte-sequence migration and the existing framing benchmark. The same migration introduced `BufferSegment`. [Hosting import #8594](https://github.com/akkadotnet/akka.net/pull/8594) · [Transport migration #8132](https://github.com/akkadotnet/akka.net/pull/8132) · [Framing benchmark #8202](https://github.com/akkadotnet/akka.net/pull/8202)

## Reproduction

From the checkout root, use a new output directory. The script extracts the two implementation files from `33d9226f0`, applies the candidate edits to namespace-renamed copies and builds a Release runner. Both sides use the same fixture, process, runtime, and BenchmarkDotNet configuration. The program requests three warmups and seven measured iterations of 150 ms each. [Candidate generation](prepare.py) · [Workloads](Program.cs)

```sh
python3 performance-review/rescan/streams-hosting/prepare.py /tmp/akka-review-hosting
dotnet /tmp/akka-review-hosting/bin/Release/net10.0/Probe.dll --filter '*'
```
