//-----------------------------------------------------------------------
// <copyright file="SlidingBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.Streams;
using Akka.Streams.Dsl;
using BenchmarkDotNet.Attributes;

namespace Akka.Benchmarks.Streams
{
    /// <summary>Measures stream throughput for overlapping sliding windows.</summary>
    [Config(typeof(ThroughputBenchmarkConfig))]
    public class SlidingBenchmarks
    {
        private const int WindowSize = 256;
        private const int WindowCount = 512;

        private ActorSystem _system = null!;
        private ActorMaterializer _materializer = null!;
        private IRunnableGraph<Task<int>> _slidingGraph = null!;

        [GlobalSetup]
        public void GlobalSetup()
        {
            _system = ActorSystem.Create("stream-throughput-bench");
            _materializer = _system.Materializer();
            _slidingGraph = Source.From(Enumerable.Range(0, WindowSize + WindowCount - 1).ToArray())
                .Sliding(WindowSize)
                .ToMaterialized(Sink.Aggregate<IEnumerable<int>, int>(0, static (index, window) =>
                {
                    if (window.First() != index || window.Last() != index + WindowSize - 1)
                        throw new InvalidOperationException("Unexpected sliding window boundaries.");
                    return index + 1;
                }), Keep.Right);
        }

        [GlobalCleanup]
        public async Task GlobalCleanup()
        {
            _materializer.Dispose();
            await _system.Terminate();
        }

        /// <summary>Materializes a graph that emits 512 overlapping windows of 256 integers.</summary>
        [Benchmark(OperationsPerInvoke = WindowCount)]
        public async Task Sliding_Overlapping_Windows_Throughput()
        {
            if (await _slidingGraph.Run(_materializer) != WindowCount)
                throw new InvalidOperationException("Unexpected sliding window count.");
        }
    }
}
