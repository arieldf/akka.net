//-----------------------------------------------------------------------
// <copyright file="SeqSinkBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.Streams;
using Akka.Streams.Dsl;
using BenchmarkDotNet.Attributes;

namespace Akka.Benchmarks.Streams
{
    /// <summary>Measures stream throughput for sequence collection.</summary>
    [Config(typeof(ThroughputBenchmarkConfig))]
    public class SeqSinkBenchmarks
    {
        private const int SequenceLength = 10_000;

        private ActorSystem _system = null!;
        private ActorMaterializer _materializer = null!;
        private IRunnableGraph<Task<IImmutableList<int>>> _sequenceGraph = null!;
        private int[] _sequenceInput = null!;

        [GlobalSetup]
        public void GlobalSetup()
        {
            _system = ActorSystem.Create("stream-throughput-bench");
            _materializer = _system.Materializer();
            _sequenceInput = Enumerable.Range(0, SequenceLength).ToArray();
            _sequenceGraph = Source.From(_sequenceInput).ToMaterialized(Sink.Seq<int>(), Keep.Right);
        }

        [GlobalCleanup]
        public async Task GlobalCleanup()
        {
            _materializer.Dispose();
            await _system.Terminate();
        }

        /// <summary>Materializes a sequence sink and verifies the 10,000 collected integers in order.</summary>
        [Benchmark(OperationsPerInvoke = SequenceLength)]
        public async Task Sink_Seq_Throughput()
        {
            var elements = await _sequenceGraph.Run(_materializer);
            if (!elements.SequenceEqual(_sequenceInput))
                throw new InvalidOperationException("Unexpected collected sequence.");
        }
    }
}
