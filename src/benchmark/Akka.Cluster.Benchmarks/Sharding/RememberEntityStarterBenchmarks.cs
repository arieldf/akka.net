//-----------------------------------------------------------------------
// <copyright file="RememberEntityStarterBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.Cluster.Sharding;
using Akka.Cluster.Sharding.Internal;
using Akka.Cluster.Tools.Singleton;
using Akka.Configuration;
using BenchmarkDotNet.Attributes;

namespace Akka.Cluster.Benchmarks.Sharding;

/// <summary>
/// Starts and stops a local remembered-entity starter after its immediate batch of five.
/// Each invocation includes actor lifecycle and dispatch, with later timer ticks outside the measurement.
/// </summary>
[Config(typeof(MicroBenchmarkConfig))]
public class RememberEntityStarterBenchmarks
{
    [Params(5, 100, 5000)]
    public int PendingEntities { get; set; }

    private ActorSystem _system = null!;
    private Props _starterProps = null!;
    private CountingRegion _region = null!;

    [GlobalSetup]
    public void Setup()
    {
        var config = ConfigurationFactory.ParseString("""
            akka.loglevel = WARNING
            akka.cluster.sharding {
                entity-recovery-strategy = constant
                entity-recovery-constant-rate-strategy.number-of-entities = 5
                entity-recovery-constant-rate-strategy.frequency = 1h
                retry-interval = 1h
            }
            """).WithFallback(ClusterSharding.DefaultConfig())
                .WithFallback(ClusterSingleton.DefaultConfig());
        _system = ActorSystem.Create("RememberEntityStarterBench", config);
        _region = new CountingRegion(((ExtendedActorSystem)_system).Provider);
        var ids = Enumerable.Range(0, PendingEntities).Select(i => $"entity-{i}").ToImmutableHashSet();
        _starterProps = RememberEntityStarter.Props(_region, _system.IgnoreRef, "shard", ids,
            ClusterShardingSettings.Create(_system));
    }

    [Benchmark]
    public async Task StartFirstBatch()
    {
        var previousStarts = _region.StartCount;
        var starter = _system.ActorOf(_starterProps);
        if (!await starter.GracefulStop(TimeSpan.FromSeconds(10)) || _region.StartCount - previousStarts != 5)
            throw new InvalidOperationException("The starter did not dispatch its initial batch.");
    }

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    private sealed class CountingRegion(IActorRefProvider provider) : MinimalActorRef
    {
        private int _startCount;

        public override ActorPath Path { get; } = provider.RootPath / "region";
        public override IActorRefProvider Provider => provider;
        public int StartCount => Volatile.Read(ref _startCount);

        protected override void TellInternal(object message, IActorRef sender)
        {
            if (message is ShardRegion.StartEntity)
                Interlocked.Increment(ref _startCount);
        }
    }
}
