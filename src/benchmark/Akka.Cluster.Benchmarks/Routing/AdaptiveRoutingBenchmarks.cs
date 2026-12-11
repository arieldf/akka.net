//-----------------------------------------------------------------------
// <copyright file="AdaptiveRoutingBenchmarks.cs" company="Akka.NET Project">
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
using Akka.Cluster.Metrics;
using Akka.Cluster.Metrics.Events;
using Akka.Cluster.Metrics.Serialization;
using Akka.Configuration;
using Akka.Routing;
using BenchmarkDotNet.Attributes;
using Metric = Akka.Cluster.Metrics.Serialization.NodeMetrics.Types.Metric;

namespace Akka.Cluster.Benchmarks.Routing;

/// <summary>Measures delivery through a local adaptive pool with a fixed cluster metrics sample.</summary>
[Config(typeof(MicroBenchmarkConfig))]
public class AdaptiveRoutingBenchmarks
{
    private const int Messages = 1_024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);
    private ActorSystem _system = null!;
    private IActorRef _router = null!;

    [Params(4, 64)]
    public int RouteeCount { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        var name = "adaptive-routing-" + Guid.NewGuid().ToString("N");
        var config = ConfigurationFactory.ParseString($$"""
            akka.actor.provider = cluster
            akka.loglevel = WARNING
            akka.cluster.metrics.collector.enabled = off
            akka.remote.artery.enabled = off
            akka.remote.enabled-transports = ["akka.remote.test"]
            akka.remote.test {
                transport-class = "Akka.Remote.Transport.TestTransport, Akka.Remote"
                applied-adapters = []
                scheme-identifier = test
                local-address = "test://{{name}}@localhost:9980"
                registry-key = "{{name}}"
            }
            """);
        _system = ActorSystem.Create(name, config);
        _router = _system.ActorOf(Props.Create<BatchSink>()
            .WithRouter(new AdaptiveLoadBalancingPool(nrOfInstances: RouteeCount)), "pool");
        var routees = await _router.Ask<Routees>(GetRoutees.Instance, Timeout);
        if (routees.Members.Count() != RouteeCount)
            throw new InvalidOperationException("Unexpected adaptive pool size.");

        var listener = await _system.ActorSelection(_router.Path / "routingLogicController").ResolveOne(Timeout);
        var metrics = new NodeMetrics(Cluster.Get(_system).SelfAddress, 1, [
            Metric.Create(StandardMetrics.CpuProcessUsage, 0.25).Value,
            Metric.Create(StandardMetrics.CpuTotalUsage, 0.25).Value,
            Metric.Create(StandardMetrics.Processors, 4).Value
        ]);
        listener.Tell(new ClusterMetricsChanged(ImmutableHashSet.Create(metrics)));
        // An identity response confirms that the local listener has processed the preceding sample.
        await listener.Ask<ActorIdentity>(new Identify("ready"), Timeout);
        var warmup = new Batch(RouteeCount);
        _router.Tell(new Broadcast(warmup));
        await warmup.Completion.WaitAsync(Timeout);
    }

    [Benchmark(OperationsPerInvoke = Messages)]
    public Task Deliver()
    {
        var batch = new Batch(Messages);
        for (var i = 0; i < Messages; i++)
            _router.Tell(batch);
        return batch.Completion.WaitAsync(Timeout);
    }

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    private sealed class Batch(int count)
    {
        private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _remaining = count;
        public Task Completion => _done.Task;

        public void Acknowledge()
        {
            if (Interlocked.Decrement(ref _remaining) == 0)
                _done.SetResult();
        }
    }

    private sealed class BatchSink : ReceiveActor
    {
        public BatchSink() => Receive<Batch>(batch => batch.Acknowledge());
    }
}
