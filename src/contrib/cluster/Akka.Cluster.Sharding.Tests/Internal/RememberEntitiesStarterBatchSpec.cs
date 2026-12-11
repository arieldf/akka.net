//-----------------------------------------------------------------------
// <copyright file="RememberEntitiesStarterBatchSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Akka.Cluster.Sharding.Internal;
using Akka.Cluster.Tools.Singleton;
using Akka.Configuration;
using Akka.TestKit;
using Akka.TestKit.Configs;
using Xunit;

namespace Akka.Cluster.Sharding.Tests.Internal;

public sealed class RememberEntitiesStarterBatchSpec : AkkaSpec
{
    private static readonly Config Config = ConfigurationFactory.ParseString("""
        akka.cluster.sharding {
            entity-recovery-strategy = constant
            entity-recovery-constant-rate-strategy.frequency = 2s
            entity-recovery-constant-rate-strategy.number-of-entities = 2
            retry-interval = 5s
        }
        """).WithFallback(TestConfigs.TestSchedulerConfig)
            .WithFallback(ClusterSharding.DefaultConfig())
            .WithFallback(ClusterSingleton.DefaultConfig());

    public RememberEntitiesStarterBatchSpec(ITestOutputHelper output) : base(Config, output)
    {
    }

    [Fact(DisplayName = "Should_WaitForAcknowledgments_When_TheFirstBatchContainsEveryEntity")]
    public async Task Should_WaitForAcknowledgments_When_TheFirstBatchContainsEveryEntity()
    {
        var ids = ImmutableHashSet.Create("a", "b");
        var region = CreateTestProbe();
        var starter = Sys.ActorOf(RememberEntityStarter.Props(region.Ref, TestActor, "shard", ids,
            ClusterShardingSettings.Create(Sys)).WithDispatcher(CallingThreadDispatcher.Id));
        Watch(starter);
        var timeout = TimeSpan.FromSeconds(3);
        var first = await region.ExpectMsgAsync<ShardRegion.StartEntity>(timeout);
        var second = await region.ExpectMsgAsync<ShardRegion.StartEntity>(timeout);
        Assert.True(ids.SetEquals(new[] { first.EntityId, second.EntityId }));
        region.Send(starter, new ShardRegion.StartEntityAck(first.EntityId, "shard"));

        ((TestScheduler)Sys.Scheduler).Advance(TimeSpan.FromSeconds(2));
        Assert.False(region.HasMessages);
        region.Send(starter, new ShardRegion.StartEntityAck(second.EntityId, "shard"));
        await ExpectTerminatedAsync(starter, timeout);
    }

    [Theory(DisplayName = "Should_StartRemainingIdsInBatchesAndRetryOnlyUnacknowledgedIds_When_TimersAdvance")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_StartRemainingIdsInBatchesAndRetryOnlyUnacknowledgedIds_When_TimersAdvance(bool useCustomComparer)
    {
        var entityIds = new[] { "a", "b", "c", "d", "e", "f" };
        IImmutableSet<string> ids = useCustomComparer
            ? entityIds.ToImmutableSortedSet(StringComparer.OrdinalIgnoreCase)
            : entityIds.ToImmutableHashSet();
        var region = CreateTestProbe();
        var shard = CreateTestProbe();
        const string shardId = "shard";
        var starter = Sys.ActorOf(RememberEntityStarter.Props(region.Ref, shard.Ref, shardId, ids,
            ClusterShardingSettings.Create(Sys)).WithDispatcher(CallingThreadDispatcher.Id));
        Watch(starter);
        var clock = (TestScheduler)Sys.Scheduler;
        var timeout = TimeSpan.FromSeconds(3);

        async Task<string> NextStart() => (await region.ExpectMsgAsync<ShardRegion.StartEntity>(timeout)).EntityId;
        void Ack(string id) => region.Send(starter, new ShardRegion.StartEntityAck(id, shardId));

        var first = await NextStart();
        var unacknowledged = await NextStart();
        Assert.True(ids.Take(2).ToImmutableHashSet().SetEquals(new[] { first, unacknowledged }));
        Assert.False(region.HasMessages);
        Ack(first);
        var pending = ids.Where(id => id != first && id != unacknowledged).ToArray();
        Ack(pending[0]);
        // The pending set uses case-sensitive entity IDs after the first batch.
        Ack(pending[1].ToUpperInvariant());

        clock.Advance(TimeSpan.FromSeconds(2));
        var second = await NextStart();
        var third = await NextStart();
        Assert.False(region.HasMessages);
        Ack(second);
        Ack(third);

        clock.Advance(TimeSpan.FromSeconds(2));
        var last = await NextStart();
        Assert.False(region.HasMessages);
        Ack(last);
        Assert.True(ids.Remove(pending[0]).SetEquals(new[] { first, unacknowledged, second, third, last }));

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(unacknowledged, await NextStart());
        Assert.False(region.HasMessages);
        Ack(unacknowledged);
        await ExpectTerminatedAsync(starter, timeout);
    }
}
