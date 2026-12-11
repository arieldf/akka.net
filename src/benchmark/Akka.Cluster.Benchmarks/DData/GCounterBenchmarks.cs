//-----------------------------------------------------------------------
// <copyright file="GCounterBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.DistributedData;
using BenchmarkDotNet.Attributes;

namespace Akka.Cluster.Benchmarks.DData;

/// <summary>Measures a local increment and delta reset on a counter with existing contributions.</summary>
[Config(typeof(MicroBenchmarkConfig))]
public class GCounterBenchmarks
{
    private UniqueAddress _local = null!;
    private GCounter _counter = null!;

    [Params(1, 16, 128)]
    public int ContributingNodes { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var state = Enumerable.Range(0, ContributingNodes)
            .ToImmutableDictionary(Node, i => 53UL + (ulong)i);
        _local = Node(0);
        _counter = new GCounter(state);

        var updated = IncrementAndResetDelta();
        if (updated.Value != _counter.Value + 1 || updated.State[_local] != state[_local] + 1 || updated.Delta != null)
            throw new InvalidOperationException("Unexpected counter state after a local increment and delta reset.");
    }

    [Benchmark]
    public GCounter IncrementAndResetDelta() => _counter.Increment(_local).ResetDelta();

    private static UniqueAddress Node(int i) => new(new Address("akka", "review", "localhost", 2552 + i), i);
}
