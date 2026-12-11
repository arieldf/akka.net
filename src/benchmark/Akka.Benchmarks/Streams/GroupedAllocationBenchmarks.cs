//-----------------------------------------------------------------------
// <copyright file="GroupedAllocationBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.Streams;
using Akka.Streams.Dsl;
using BenchmarkDotNet.Attributes;

namespace Akka.Benchmarks.Streams;

/// <summary>
/// Measures the cost of completing a stream with one partial or one full group.
/// </summary>
[Config(typeof(ThroughputBenchmarkConfig))]
public class GroupedAllocationBenchmarks
{
    private ActorSystem _system = null!;
    private ActorMaterializer _materializer = null!;
    private Source<IEnumerable<int>, NotUsed> _partial = null!;
    private Source<IEnumerable<int>, NotUsed> _full = null!;

    [Params(128, 100_000)]
    public int GroupSize { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _system = ActorSystem.Create("grouped-bench", "akka.log-dead-letters = off");
        _materializer = _system.Materializer();
        _partial = Source.Single(1).Grouped(GroupSize);
        _full = Source.From(Enumerable.Range(1, GroupSize)).Grouped(GroupSize);
    }

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    [Benchmark]
    public Task PartialGroup() => _partial.RunWith(Sink.Ignore<IEnumerable<int>>(), _materializer);

    [Benchmark]
    public Task FullGroup() => _full.RunWith(Sink.Ignore<IEnumerable<int>>(), _materializer);
}
