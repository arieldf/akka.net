//-----------------------------------------------------------------------
// <copyright file="DeltaPropagationSelectorSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.CodeDom;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Akka.Actor;
using Akka.Cluster;
using Akka.DistributedData.Internal;
using FluentAssertions;
using Xunit;

namespace Akka.DistributedData.Tests
{
    [Collection("DistributedDataSpec")]
    public class DeltaPropagationSelectorSpec
    {
        private class TestSelector : DeltaPropagationSelector
        {
            private readonly UniqueAddress selfUniqueAddress;

            public TestSelector(UniqueAddress selfUniqueAddress, ImmutableArray<Address> allNodes, int maxDeltaSize = 10)
            {
                this.selfUniqueAddress = selfUniqueAddress;
                AllNodes = allNodes;
                MaxDeltaSize = maxDeltaSize;
            }

            public override int GossipInternalDivisor { get; } = 5;
            protected override ImmutableArray<Address> AllNodes { get; }
            protected override int MaxDeltaSize { get; }

            protected override DeltaPropagation CreateDeltaPropagation(ImmutableDictionary<string, (IReplicatedData, long, long)> deltas) =>
                new(selfUniqueAddress, false, deltas
                    .Select(kv => new KeyValuePair<string, Delta>(kv.Key, new Delta(new DataEnvelope(kv.Value.Item1), kv.Value.Item2, kv.Value.Item3)))
                    .ToImmutableDictionary());

            public DataEnvelope CreateEnvelope(DataEnvelope currentEnvelope, IReplicatedData delta) =>
                CreateDeltaEnvelope(currentEnvelope, delta);
        }

        private class TestSelector2 : TestSelector
        {
            public override int NodeSliceSize(int allNodesSize) => 1;

            public TestSelector2(UniqueAddress selfUniqueAddress, ImmutableArray<Address> allNodes) : base(selfUniqueAddress, allNodes)
            {
            }
        }

        private static readonly GSet<string> DeltaA = GSet<string>.Empty.Add("a");
        private static readonly GSet<string> DeltaB = GSet<string>.Empty.Add("b");
        private static readonly GSet<string> DeltaC = GSet<string>.Empty.Add("c");

        private readonly UniqueAddress selfUniqueAddress;
        private readonly ImmutableArray<Address> nodes;

        public DeltaPropagationSelectorSpec()
        {
            this.selfUniqueAddress = new UniqueAddress(new Address("akka", "Sys", "localhost", 4999), 1);
            this.nodes = Enumerable.Range(2500, 100)
                .Select(i => new Address("akka", "Sys", "localhost", i))
                .ToImmutableArray();
        }

        [Fact]
        public void DeltaPropagationSelector_must_collect_none_when_no_nodes()
        {
            var selector = new TestSelector(selfUniqueAddress, ImmutableArray<Address>.Empty);
            selector.Update("A", DeltaA);
            selector.CollectPropagations().Should().BeEmpty();
            selector.CleanupDeltaEntries();
            selector.HasDeltaEntries("A").Should().BeFalse();
        }

        [Fact]
        public void DeltaPropagationSelector_must_collect_1_when_one_node()
        {
            var selector = new TestSelector(selfUniqueAddress, nodes.Take(1).ToImmutableArray());
            selector.Update("A", DeltaA);
            selector.Update("B", DeltaB);
            selector.CleanupDeltaEntries();
            selector.HasDeltaEntries("A").Should().BeTrue();
            selector.HasDeltaEntries("B").Should().BeTrue();
            var expected = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(DeltaA), 1L, 1L))
                .Add("B", new Delta(new DataEnvelope(DeltaB), 1L, 1L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected), }));
            selector.CollectPropagations().Should().BeEmpty();
            selector.CleanupDeltaEntries();
            selector.HasDeltaEntries("A").Should().BeFalse();
            selector.HasDeltaEntries("B").Should().BeFalse();
        }

        [Fact]
        public void DeltaPropagationSelector_must_collect_2_plus_1_when_three_node()
        {
            var selector = new TestSelector(selfUniqueAddress, nodes.Take(3).ToImmutableArray());
            selector.Update("A", DeltaA);
            selector.Update("B", DeltaB);
            var expected = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(DeltaA), 1L, 1L))
                .Add("B", new Delta(new DataEnvelope(DeltaB), 1L, 1L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[]
            {
                new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected),
                new KeyValuePair<Address, DeltaPropagation>(nodes[1], expected),
            }));
            selector.CleanupDeltaEntries();
            selector.HasDeltaEntries("A").Should().BeTrue();
            selector.HasDeltaEntries("B").Should().BeTrue();
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[2], expected), }));
            selector.CollectPropagations().Should().BeEmpty();
            selector.CleanupDeltaEntries();
            selector.HasDeltaEntries("A").Should().BeFalse();
            selector.HasDeltaEntries("B").Should().BeFalse();
        }

        [Fact]
        public void DeltaPropagationSelector_must_keep_track_of_deltas_per_node()
        {
            var selector = new TestSelector(selfUniqueAddress, nodes.Take(3).ToImmutableArray());
            selector.Update("A", DeltaA);
            selector.Update("B", DeltaB);
            var expected = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(DeltaA), 1L, 1L))
                .Add("B", new Delta(new DataEnvelope(DeltaB), 1L, 1L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[]
            {
                new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected),
                new KeyValuePair<Address, DeltaPropagation>(nodes[1], expected),
            }));
            // new update before previous was propagated to all nodes
            selector.Update("C", DeltaC);
            var expected2 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(DeltaA), 1L, 1L))
                .Add("B", new Delta(new DataEnvelope(DeltaB), 1L, 1L))
                .Add("C", new Delta(new DataEnvelope(DeltaC), 1L, 1L)));
            var expected3 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("C", new Delta(new DataEnvelope(DeltaC), 1L, 1L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[]
            {
                new KeyValuePair<Address, DeltaPropagation>(nodes[2], expected2),
                new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected3),
            }));
            selector.CleanupDeltaEntries();
            selector.HasDeltaEntries("A").Should().BeFalse();
            selector.HasDeltaEntries("B").Should().BeFalse();
            selector.HasDeltaEntries("C").Should().BeTrue();
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[1], expected3), }));
            selector.CollectPropagations().Should().BeEmpty();
            selector.CleanupDeltaEntries();
            selector.HasDeltaEntries("C").Should().BeFalse();
        }

        [Fact(DisplayName = "Cleanup should keep pending deltas and preserve versions for fully propagated keys")]
        public void Should_ResumeAtNextVersion_When_DrainedKeyChangesAfterCleanup()
        {
            var selector = new TestSelector2(selfUniqueAddress, [nodes[0], nodes[1]]);
            selector.Update("A", DeltaA);
            selector.CollectPropagations();
            selector.Update("B", DeltaB);
            selector.CollectPropagations();

            // Both peers received A, but only the second received B.
            selector.CleanupDeltaEntries();
            Assert.False(selector.HasDeltaEntries("A"));
            Assert.True(selector.HasDeltaEntries("B"));
            Assert.Equal(1L, selector.CurrentVersion("A"));

            selector.Update("A", DeltaC);
            var first = selector.CollectPropagations()[nodes[0]].Deltas;
            Assert.Equal(1L, first["B"].FromSeqNr);
            Assert.Equal(2L, first["A"].FromSeqNr);
            Assert.Same(DeltaC, first["A"].DataEnvelope.Data);
            var second = selector.CollectPropagations()[nodes[1]].Deltas;
            Assert.False(second.ContainsKey("B"));
            Assert.Equal(2L, second["A"].FromSeqNr);

            selector.CleanupDeltaEntries();
            Assert.False(selector.HasDeltaEntries("A"));
            Assert.False(selector.HasDeltaEntries("B"));
            Assert.Empty(selector.CollectPropagations());

            // A returning peer receives the next change without resetting the key's version.
            selector.CleanupRemovedNode(nodes[1]);
            selector.Update("A", DeltaA);
            Assert.Equal(3L, selector.CollectPropagations()[nodes[1]].Deltas["A"].FromSeqNr);
        }

        [Fact]
        public void DeltaPropagationSelector_must_bump_version_for_each_update()
        {
            var delta1 = GSet<string>.Empty.Add("a1");
            var delta2 = GSet<string>.Empty.Add("a2");
            var delta3 = GSet<string>.Empty.Add("a3");

            var selector = new TestSelector(selfUniqueAddress, nodes.Take(1).ToImmutableArray());
            selector.Update("A", delta1);
            selector.CurrentVersion("A").Should().Be(1L);
            selector.Update("A", delta2);
            selector.CurrentVersion("A").Should().Be(2L);
            var expected1 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(delta1.Merge(delta2)), 1L, 2L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected1), }));
            selector.Update("A", delta3);
            selector.CurrentVersion("A").Should().Be(3L);
            var expected2 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(delta3), 3L, 3L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected2), }));
            selector.CollectPropagations().Should().BeEmpty();
        }

        [Fact(DisplayName = "A no-op dictionary update followed by an edit should fall back to full-state gossip")]
        public void Should_PreserveVersionRange_When_NoOpPrecedesDictionaryEdit()
        {
            var counters = PNCounterDictionary<string>.Empty.Increment(selfUniqueAddress, "a").ResetDelta();
            var multi = ORMultiValueDictionary<string, int>.EmptyWithValueDeltas.AddItem(selfUniqueAddress, "a", 1).ResetDelta();
            var unchanged = multi.ReplaceItem(selfUniqueAddress, "a", 1, 1);

            Assert.Null(counters.Delta);
            Assert.Null(unchanged.Delta);
            Assert.Null(ORMultiValueDictionary<string, int>.Empty.Delta);
            Check(counters, counters.Increment(selfUniqueAddress, "b"));
            Check(unchanged, unchanged.AddItem(selfUniqueAddress, "a", 2));

            void Check(IDeltaReplicatedData before, IDeltaReplicatedData after)
            {
                var selector = new TestSelector(selfUniqueAddress, [nodes[0]]);
                selector.Update("A", before.Delta ?? DeltaPropagation.NoDeltaPlaceholder);
                Assert.NotNull(after.Delta);
                selector.Update("A", after.Delta);

                var group = selector.CollectPropagations()[nodes[0]].Deltas["A"];
                Assert.Same(DeltaPropagation.NoDeltaPlaceholder, group.DataEnvelope.Data);
                Assert.Equal(1L, group.FromSeqNr);
                Assert.Equal(2L, group.ToSeqNr);
            }
        }

        [Fact]
        public void DeltaPropagationSelector_must_merge_deltas()
        {
            var delta1 = GSet<string>.Empty.Add("a1");
            var delta2 = GSet<string>.Empty.Add("a2");
            var delta3 = GSet<string>.Empty.Add("a3");

            var selector = new TestSelector2(selfUniqueAddress, nodes.Take(3).ToImmutableArray());

            selector.Update("A", delta1);
            var expected1 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(delta1), 1L, 1L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected1), }));

            selector.Update("A", delta2);
            var expected2 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(delta1.Merge(delta2)), 1L, 2L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[1], expected2), }));

            selector.Update("A", delta3);
            var expected3 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(delta1.Merge(delta2).Merge(delta3)), 1L, 3L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[2], expected3), }));

            var expected4 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(delta2.Merge(delta3)), 2L, 3L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[0], expected4), }));

            var expected5 = new DeltaPropagation(selfUniqueAddress, false, ImmutableDictionary<string, Delta>.Empty
                .Add("A", new Delta(new DataEnvelope(delta3), 3L, 3L)));
            selector.CollectPropagations().Should().Equal(ImmutableDictionary.CreateRange(new[] { new KeyValuePair<Address, DeltaPropagation>(nodes[1], expected5), }));

            selector.CollectPropagations().Should().BeEmpty();
        }

        [Fact]
        public void DeltaPropagationSelector_must_calculate_right_slice_size()
        {
            var selector = new TestSelector(selfUniqueAddress, nodes);
            selector.NodeSliceSize(0).Should().Be(0);
            selector.NodeSliceSize(1).Should().Be(1);

            for (int i = 2; i < 10; i++) selector.NodeSliceSize(i).Should().Be(2);
            for (int i = 10; i < 15; i++) selector.NodeSliceSize(i).Should().Be(3);
            for (int i = 15; i < 20; i++) selector.NodeSliceSize(i).Should().Be(4);
            for (int i = 20; i < 25; i++) selector.NodeSliceSize(i).Should().Be(5);
            for (int i = 25; i < 30; i++) selector.NodeSliceSize(i).Should().Be(6);
            for (int i = 30; i < 35; i++) selector.NodeSliceSize(i).Should().Be(7);
            for (int i = 35; i < 40; i++) selector.NodeSliceSize(i).Should().Be(8);
            for (int i = 40; i < 45; i++) selector.NodeSliceSize(i).Should().Be(9);
            for (int i = 45; i < 200; i++) selector.NodeSliceSize(i).Should().Be(10);
        }

        [Theory(DisplayName = "A single dictionary update should respect the maximum delta size")]
        [InlineData(50, false)]
        [InlineData(51, true)]
        public void Should_ApplyMaxDeltaSize_When_OneUpdateContainsManyOperations(int count, bool discard)
        {
            var selector = new TestSelector(selfUniqueAddress, [nodes[0], nodes[1]], maxDeltaSize: 50);
            var dictionary = PNCounterDictionary<int>.Empty;
            for (var i = 0; i < count; i++)
            {
                dictionary = dictionary.Increment(selfUniqueAddress, i);
            }

            var delta = dictionary.Delta;
            Assert.Equal(count, Assert.IsAssignableFrom<IReplicatedDeltaSize>(delta).DeltaSize);
            selector.Update("A", delta);

            var propagations = selector.CollectPropagations();
            Assert.Equal(2, propagations.Count);
            foreach (var propagation in propagations.Values)
            {
                var group = propagation.Deltas["A"];
                Assert.Same(discard ? DeltaPropagation.NoDeltaPlaceholder : delta, group.DataEnvelope.Data);
                Assert.Equal(1L, group.FromSeqNr);
                Assert.Equal(1L, group.ToSeqNr);
            }

            selector.Update("A", dictionary.ResetDelta().Increment(selfUniqueAddress, 0).Delta);
            var next = selector.CollectPropagations()[nodes[0]].Deltas["A"];
            Assert.NotSame(DeltaPropagation.NoDeltaPlaceholder, next.DataEnvelope.Data);
            Assert.Equal(2L, next.FromSeqNr);
            Assert.Equal(2L, next.ToSeqNr);
        }

        [Fact]
        public void DeltaPropagationSelector_must_discard_too_large_deltas()
        {
            var selector = new TestSelector2(selfUniqueAddress, nodes.Take(3).ToImmutableArray());
            var data = PNCounterDictionary<string>.Empty;
            for (int i = 1; i <= 1000; i++)
            {
                var d = data.ResetDelta().Increment(selfUniqueAddress, (i % 2).ToString(), 1);
                selector.Update("A", d.Delta);
                data = d;
            }

            var expected = new DeltaPropagation(selfUniqueAddress, false, new Dictionary<string, Delta>
            {
                { "A", new Delta(new DataEnvelope(DeltaPropagation.NoDeltaPlaceholder), 1L, 1000L) }
            }.ToImmutableDictionary());
            selector.CollectPropagations().Should().Equal(new Dictionary<Address, DeltaPropagation>
            {
                { nodes[0], expected }
            });
        }

        [Fact]
        public void DeltaPropagationSelector_must_use_full_envelope_when_pruning_has_been_performed()
        {
            var selector = new TestSelector(selfUniqueAddress, nodes.Take(1).ToImmutableArray());
            var pruning = ImmutableDictionary<UniqueAddress, IPruningState>.Empty
                .Add(selfUniqueAddress, new PruningPerformed(DateTime.UtcNow.AddMinutes(1)));
            var currentEnvelope = new DataEnvelope(
                GSet<string>.Empty.Add("full-state"),
                pruning,
                VersionVector.Create(selfUniqueAddress, 1L));
            var delta = GSet<string>.Empty.Add("delta-only");

            selector.CreateEnvelope(currentEnvelope, delta).Should().BeSameAs(currentEnvelope);
        }
    }
}
