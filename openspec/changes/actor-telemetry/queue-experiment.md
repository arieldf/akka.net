# Queue representation pilot

The [BenchmarkDotNet experiment](../../../src/benchmark/Akka.Benchmarks/Actor/ActorTelemetryQueueBenchmarks.cs) alternates bursts of 1,000 enqueues and dequeues on a single thread. Setup checks the identity, timestamp and parent for each delivery of the same payload. Parent presence refers to available context, including what could be an unsampled parent in production.

| Entry | Value size | Additional allocation per parent | 0% parents | 1% parents | 100% parents |
| --- | ---: | ---: | ---: | ---: | ---: |
| Existing envelope | 16 B | None | 20.32 ns | 19.63 ns | 21.09 ns |
| Timestamp and inline context | 56 B | None | 35.87 ns | 35.88 ns | 32.10 ns |
| Timestamp and optional context reference | 32 B | 48 B | 26.50 ns | 30.55 ns | 36.83 ns |

The last three columns are mean times for an enqueue and dequeue pair. Sizes exclude queue storage overhead. These short, in-process measurements on macOS x64 with SDK 10.0.403 and runtime 10.0.14 have wide confidence intervals. The environment could neither report the processor model nor raise priority. Inputs were precomputed. No actors, dispatcher, clock reads or exporters participated.

```sh
dotnet build src/benchmark/Akka.Benchmarks -c Release
dotnet src/benchmark/Akka.Benchmarks/bin/Release/net10.0/Akka.Benchmarks.dll --filter '*ActorTelemetryQueueBenchmarks*' --inProcess --warmupCount 2 --iterationCount 3 --iterationTime 200
```

**Decision remains open.** At 100% parent presence the compact representation allocates an extra object for every delivery. At 0% it keeps unused context storage out of each entry. Keep the existing envelope for disabled systems. Compare retained queue memory and allocation pressure on real fan-in and async workloads before choosing either enabled representation.
