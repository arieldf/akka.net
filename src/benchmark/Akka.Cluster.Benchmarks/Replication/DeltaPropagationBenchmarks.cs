//-----------------------------------------------------------------------
// <copyright file="DeltaPropagationBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System.Collections.Immutable;
using Akka.Actor;
using Akka.DistributedData;
using Akka.DistributedData.Internal;
using BenchmarkDotNet.Attributes;

namespace Akka.Cluster.Benchmarks.Replication
{
    [MemoryDiagnoser]
    public class DeltaPropagationBenchmarks
    {
        private sealed class Selector : DeltaPropagationSelector
        {
            private readonly UniqueAddress _self = new(new Address("akka", "Sys", "localhost", 2550), 1);
            public override int GossipInternalDivisor => 5;
            protected override int MaxDeltaSize => 50;
            protected override ImmutableArray<Address> AllNodes { get; } =
                [new Address("akka", "Sys", "localhost", 2551), new Address("akka", "Sys", "localhost", 2552)];

            protected override DeltaPropagation CreateDeltaPropagation(
                ImmutableDictionary<string, (IReplicatedData data, long from, long to)> deltas) =>
                new(_self, false, deltas.ToImmutableDictionary(entry => entry.Key, entry =>
                    new Delta(new DataEnvelope(entry.Value.data), entry.Value.from, entry.Value.to)));
        }

        private Selector _selector = null!;

        [Params(0, 100, 10000)]
        public int Keys { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            _selector = new Selector();
            var delta = GSet<string>.Empty.Add("a");
            for (var i = 0; i < Keys; i++)
            {
                _selector.Update(i.ToString(), delta);
            }

            _selector.CollectPropagations();
            _selector.CleanupDeltaEntries();
        }

        [Benchmark]
        public int IdleGossipCycle()
        {
            var sent = 0;
            for (var tick = 0; tick < _selector.GossipInternalDivisor; tick++)
            {
                sent += _selector.CollectPropagations().Count;
            }

            _selector.CleanupDeltaEntries();
            return sent;
        }
    }
}
