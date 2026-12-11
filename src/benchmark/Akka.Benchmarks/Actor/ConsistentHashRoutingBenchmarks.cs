//-----------------------------------------------------------------------
// <copyright file="ConsistentHashRoutingBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.Routing;
using BenchmarkDotNet.Attributes;
using static Akka.Benchmarks.Configurations.BenchmarkCategories;

namespace Akka.Benchmarks.Actor;

/// <summary>
/// Measures route selection against a stable ring, an equivalent array, and alternating memberships.
/// </summary>
[Config(typeof(MicroBenchmarkConfig))]
[BenchmarkCategory(MicroBenchmark, AkkaActorBenchmark)]
public class ConsistentHashRoutingBenchmarks
{
    private const int KeyCount = 128;
    private ActorSystem _system = null!;
    private ConsistentHashingRoutingLogic _logic = null!;
    private Routee[] _routees = null!;
    private Routee[] _equivalentRoutees = null!;
    private Routee[] _changedRoutees = null!;
    private string[] _keys = null!;
    private int _keyIndex;

    [Params(4, 64, 512)]
    public int RouteeCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _system = ActorSystem.Create("ConsistentHashRouting");
        _logic = new ConsistentHashingRoutingLogic(_system, 10, key => key);
        _routees = Enumerable.Range(0, RouteeCount).Select(i => (Routee)new NamedRoutee(i)).ToArray();
        _equivalentRoutees = (Routee[])_routees.Clone();
        _changedRoutees = (Routee[])_routees.Clone();
        _changedRoutees[^1] = new NamedRoutee(RouteeCount);
        _keys = Enumerable.Range(0, KeyCount).Select(i => $"key-{i}").ToArray();

        var destinations = _keys.Select(key => _logic.Select(key, _routees)).ToArray();
        if (destinations.Contains(Routee.NoRoutee) || destinations.Distinct().Count() < 2)
            throw new InvalidOperationException("The benchmark keys must reach multiple routees.");
    }

    [Benchmark]
    public Routee StableArray() => _logic.Select(NextKey(), _routees);

    [Benchmark]
    public Routee EquivalentArray() => _logic.Select(NextKey(), _equivalentRoutees);

    [Benchmark]
    public Routee ChangedMembership()
    {
        var routees = (_keyIndex & 1) == 0 ? _changedRoutees : _routees;
        return _logic.Select(NextKey(), routees);
    }

    private string NextKey() => _keys[_keyIndex++ & (KeyCount - 1)];

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    private sealed class NamedRoutee(int id) : Routee
    {
        public override string ToString() => $"routee-{id}";
    }
}
