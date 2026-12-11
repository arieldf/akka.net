//-----------------------------------------------------------------------
// <copyright file="GCounterSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System.Collections.Immutable;
using System.Numerics;
using Akka.Actor;
using Akka.Cluster;
using FluentAssertions;
using Xunit;

namespace Akka.DistributedData.Tests
{
    [Collection("DistributedDataSpec")]
    public class GCounterSpec
    {
        private readonly UniqueAddress _node1 = new(new Actor.Address("akka.tcp", "Sys", "localhost", 2551), 1);
        private readonly UniqueAddress _node2 = new(new Actor.Address("akka.tcp", "Sys", "localhost", 2552), 2);
        private readonly UniqueAddress _node3 = new(new Actor.Address("akka.tcp", "Sys", "localhost", 2553), 3);

        public GCounterSpec(ITestOutputHelper output)
        {
        }

        [Fact]
        public void GCounter_must_be_able_to_increment_each_node_record_by_one()
        {
            var c1 = new GCounter();
            var c2 = c1.Increment(_node1);
            var c3 = c2.Increment(_node1);
            var c4 = c3.Increment(_node2);
            var c5 = c4.Increment(_node2);
            var c6 = c5.Increment(_node2);

            c6.State[_node1].Should().Be(2);
            c6.State[_node2].Should().Be(3);

            var otherIncarnation = new UniqueAddress(_node2.Address, _node1.Uid);
            var left = c1.Increment(_node1, 2).Increment(otherIncarnation, 3);
            var right = c1.Increment(otherIncarnation, 3).Increment(_node1, 2);
            Assert.Multiple(
                () => Assert.True(left.Equals(right)),
                () => Assert.Equal(left.GetHashCode(), right.GetHashCode()));
        }

        [Fact]
        public void GCounter_must_be_able_to_increment_each_node_record_by_arbitrary_delta()
        {
            var c1 = new GCounter();
            var c2 = c1.Increment(_node1, 3);
            var c3 = c2.Increment(_node1, 4);
            var c4 = c3.Increment(_node2, 2);
            var c5 = c4.Increment(_node2, 7);
            var c6 = c5.Increment(_node2);

            c6.State[_node1].Should().Be(7);
            c6.State[_node2].Should().Be(10);
        }

        [Fact]
        public void GCounter_must_be_able_to_summarize_the_history_to_the_correct_aggregated_value()
        {
            var c1 = new GCounter();
            var c2 = c1.Increment(_node1, 3);
            var c3 = c2.Increment(_node1, 4);
            var c4 = c3.Increment(_node2, 2);
            var c5 = c4.Increment(_node2, 7);
            var c6 = c5.Increment(_node2);

            c6.State[_node1].Should().Be(7);
            c6.State[_node2].Should().Be(10);
            c6.Value.Should().Be(17);
        }

        [Fact(DisplayName = "GCounter preserves unsigned total and component wraparound across a delta reset")]
        public void Should_PreserveUnsignedTotals_When_AnIncrementOverflows()
        {
            var initial = new GCounter(ImmutableDictionary<UniqueAddress, ulong>.Empty
                .Add(_node1, ulong.MaxValue - 1)
                .Add(_node2, 1));

            var totalWrapped = initial.Increment(_node3, 2);
            var componentWrapped = totalWrapped.Increment(_node1, 3);
            var reset = componentWrapped.ResetDelta();

            Assert.Equal(ulong.MaxValue, initial.Value);
            Assert.Equal(1UL, totalWrapped.Value);
            Assert.Equal(1UL, componentWrapped.State[_node1]);
            Assert.Equal(4UL, componentWrapped.Value);
            Assert.Equal(3UL, componentWrapped.Delta.Value);
            Assert.Same(componentWrapped.State, reset.State);
            Assert.Equal(4UL, reset.Value);
            Assert.Null(reset.Delta);
            Assert.Same(reset, reset.ResetDelta());
            Assert.Same(reset, reset.Increment(_node1, 0));
        }

        [Fact(DisplayName = "GCounter preserves fast-forward merges and new deltas after resetting")]
        public void Should_PreserveMergedValues_When_IncrementingAfterDeltaReset()
        {
            var original = GCounter.Empty;
            var reset = original.Increment(_node1, 5).Increment(_node2, 7).ResetDelta();
            Assert.Same(reset, original.Merge(reset));

            var updated = reset.Increment(_node2, 3);
            Assert.Equal(15UL, updated.Value);
            Assert.Equal(10UL, updated.Delta.Value);
            Assert.False(updated.Delta.State.ContainsKey(_node1));

            var peer = GCounter.Empty.Increment(_node1, 8);
            Assert.Equal(18UL, peer.MergeDelta(updated.Delta).Value);
            Assert.Equal(18UL, updated.Merge(peer).Value);
        }

        [Fact]
        public void GCounter_must_be_able_to_have_its_history_correctly_merged_with_another_GCounter1()
        {
            // counter 1
            var c11 = new GCounter();
            var c12 = c11.Increment(_node1, 3);
            var c13 = c12.Increment(_node1, 4);
            var c14 = c13.Increment(_node2, 2);
            var c15 = c14.Increment(_node2, 7);
            var c16 = c15.Increment(_node2);

            Assert.Equal(7UL, c16.State[_node1]);
            Assert.Equal(10UL, c16.State[_node2]);
            Assert.Equal(17UL, c16.Value);

            // counter 2
            var c21 = new GCounter();
            var c22 = c21.Increment(_node1, 2);
            var c23 = c22.Increment(_node1, 2);
            var c24 = c23.Increment(_node2, 3);
            var c25 = c24.Increment(_node2, 2);
            var c26 = c25.Increment(_node2);

            Assert.Equal(4UL, c26.State[_node1]);
            Assert.Equal(6UL, c26.State[_node2]);
            Assert.Equal(10UL, c26.Value);

            // merge both ways
            var merged1 = c16.Merge(c26);

            Assert.Equal(7UL, merged1.State[_node1]);
            Assert.Equal(10UL, merged1.State[_node2]);
            Assert.Equal(17UL, merged1.Value);

            var merged2 = c16.Merge(c26);

            Assert.Equal(7UL, merged2.State[_node1]);
            Assert.Equal(10UL, merged2.State[_node2]);
            Assert.Equal(17UL, merged2.Value);
        }

        [Fact]
        public void GCounter_must_be_able_to_have_its_history_correctly_merged_with_another_GCounter2()
        {
            // counter 1
            var c11 = new GCounter();
            var c12 = c11.Increment(_node1, 2);
            var c13 = c12.Increment(_node1, 2);
            var c14 = c13.Increment(_node2, 2);
            var c15 = c14.Increment(_node2, 7);
            var c16 = c15.Increment(_node2);

            Assert.Equal(4UL, c16.State[_node1]);
            Assert.Equal(10UL, c16.State[_node2]);
            Assert.Equal(14UL, c16.Value);

            // counter 2
            var c21 = new GCounter();
            var c22 = c21.Increment(_node1, 3);
            var c23 = c22.Increment(_node1, 4);
            var c24 = c23.Increment(_node2, 3);
            var c25 = c24.Increment(_node2, 2);
            var c26 = c25.Increment(_node2);

            Assert.Equal(7UL, c26.State[_node1]);
            Assert.Equal(6UL, c26.State[_node2]);
            Assert.Equal(13UL, c26.Value);

            // merge both ways
            var merged1 = c16.Merge(c26);

            Assert.Equal(7UL, merged1.State[_node1]);
            Assert.Equal(10UL, merged1.State[_node2]);
            Assert.Equal(17UL, merged1.Value);

            var merged2 = c16.Merge(c26);

            Assert.Equal(7UL, merged2.State[_node1]);
            Assert.Equal(10UL, merged2.State[_node2]);
            Assert.Equal(17UL, merged2.Value);
        }

        [Fact]
        public void GCounter_must_support_pruning()
        {
            var c1 = new GCounter();
            var c2 = c1.Increment(_node1);
            var c3 = c2.Increment(_node2);

            Assert.True(c2.NeedPruningFrom(_node1));
            Assert.False(c2.NeedPruningFrom(_node2));
            Assert.True(c3.NeedPruningFrom(_node1));
            Assert.True(c3.NeedPruningFrom(_node2));
            Assert.Equal(2UL, c3.Value);

            var c4 = c3.Prune(_node1, _node2);
            Assert.True(c4.NeedPruningFrom(_node2));
            Assert.False(c4.NeedPruningFrom(_node1));
            Assert.Equal(2UL, c4.Value);

            var c5 = c4.Increment(_node1).PruningCleanup(_node1);
            Assert.False(c5.NeedPruningFrom(_node1));
            Assert.Equal(2UL, c4.Value);
        }

        [Fact]
        public void GCounter_equality_must_factor_nodes()
        {
            var c1 = new GCounter();
            var c2 = c1.Increment(_node1);
            var c3 = c1.Increment(_node2);

            c2.Equals(c3).Should().BeFalse();
        }
    }
}
