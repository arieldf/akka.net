//-----------------------------------------------------------------------
// <copyright file="AdaptiveLoadBalancingRoutingLogicSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2025 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System.Collections.Immutable;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Cluster.Metrics.Events;
using Akka.Cluster.Metrics.Serialization;
using Akka.Configuration;
using Akka.Routing;
using Akka.TestKit;
using Xunit;

namespace Akka.Cluster.Metrics.Tests;

public sealed class AdaptiveLoadBalancingRoutingLogicSpec : AkkaSpec
{
    private static readonly Config ClusterConfig = ConfigurationFactory.ParseString("""
        akka.actor.provider = cluster
        akka.remote.classic.netty.tcp.port = 0
        akka.remote.artery.canonical.port = 0
        """);

    public AdaptiveLoadBalancingRoutingLogicSpec(ITestOutputHelper output) : base(ClusterConfig, output)
    {
    }

    [Fact(DisplayName = "Adaptive routing returns the current wrapper after an in-place routee replacement")]
    public void Should_SelectCurrentInstance_When_CallerReplacesEquivalentRoutee()
    {
        var logic = new AdaptiveLoadBalancingRoutingLogic(Sys);
        Routee[] routees = [new ActorRefRoutee(TestActor)];
        Assert.Same(routees[0], logic.Select("before", routees));

        routees[0] = new ActorRefRoutee(TestActor);
        Assert.Same(routees[0], logic.Select("after", routees));
    }

    [Fact(DisplayName = "Adaptive routing refreshes stable routees when reported capacity changes")]
    public void Should_RefreshWeights_When_CpuMetricsChange()
    {
        var logic = new AdaptiveLoadBalancingRoutingLogic(Sys, CpuMetricsSelector.Instance);
        Routee[] routees = [new ActorRefRoutee(TestActor)];
        Assert.Same(routees[0], logic.Select("initial", routees));

        logic.MetricsChanged(CpuLoad(1));
        Assert.Same(Routee.NoRoutee, logic.Select("busy", routees));

        logic.MetricsChanged(CpuLoad(0.5));
        Assert.Same(routees[0], logic.Select("available", routees));
    }

    [Fact(DisplayName = "Adaptive routing observes custom selector changes between metrics updates")]
    public void Should_RecomputeWeights_When_CustomSelectorChanges()
    {
        var selector = new MutableSelector(Cluster.Get(Sys).SelfAddress);
        var logic = new AdaptiveLoadBalancingRoutingLogic(Sys, selector);
        Routee[] routees = [new ActorRefRoutee(TestActor)];
        Assert.Same(routees[0], logic.Select("available", routees));

        selector.Weight = 0;
        Assert.Same(Routee.NoRoutee, logic.Select("busy", routees));
    }

    [Fact(DisplayName = "Concurrent route changes preserve the published metrics and each sender's routees")]
    public void Should_PreserveSourceRouteesAndUpdatedMetrics_When_SendersChangeRoutees()
    {
        var logic = new AdaptiveLoadBalancingRoutingLogic(Sys, CpuMetricsSelector.Instance);
        var actor = TestActor;
        var busy = CpuLoad(1);
        Parallel.For(0, 128, i =>
        {
            if (i == 64)
            {
                logic.MetricsChanged(busy);
                return;
            }

            Routee[] routees = [new ActorRefRoutee(actor)];
            var selected = logic.Select("route", routees);
            if (!ReferenceEquals(Routee.NoRoutee, selected))
                Assert.Same(routees[0], selected);
        });

        Assert.Same(Routee.NoRoutee, logic.Select("after", [new ActorRefRoutee(actor)]));
    }

    private ClusterMetricsChanged CpuLoad(double load)
    {
        var metrics = new NodeMetrics(Cluster.Get(Sys).SelfAddress, 1, [
            NodeMetrics.Types.Metric.Create(StandardMetrics.CpuProcessUsage, load).Value,
            NodeMetrics.Types.Metric.Create(StandardMetrics.CpuTotalUsage, load).Value,
            NodeMetrics.Types.Metric.Create(StandardMetrics.Processors, 4).Value
        ]);
        return new ClusterMetricsChanged(ImmutableHashSet.Create(metrics));
    }

    private sealed class MutableSelector(Address address) : IMetricsSelector
    {
        public int Weight { get; set; } = 1;

        public IImmutableDictionary<Address, int> Weights(IImmutableSet<NodeMetrics> nodeMetrics)
            => ImmutableDictionary<Address, int>.Empty.Add(address, Weight);
    }
}
