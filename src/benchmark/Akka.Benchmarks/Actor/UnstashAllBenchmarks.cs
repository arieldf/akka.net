//-----------------------------------------------------------------------
// <copyright file="UnstashAllBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using BenchmarkDotNet.Attributes;

namespace Akka.Benchmarks.Actor
{
    [MemoryDiagnoser]
    public class UnstashAllBenchmarks
    {
        private sealed class BatchActor : ReceiveActor, IWithUnboundedStash
        {
            private IActorRef _replyTo = ActorRefs.Nobody;
            private int _received;
            private int _expected;

            public IStash Stash { get; set; } = null!;

            public BatchActor()
            {
                Receive<Envelope[]>(batch =>
                {
                    _replyTo = Sender;
                    _received = 0;
                    _expected = batch.Length;
                    Stash.Prepend(batch);
                    Stash.UnstashAll();
                });
                Receive<int>(index =>
                {
                    if (index != _received)
                        throw new InvalidOperationException("Unexpected envelope order.");

                    if (++_received == _expected)
                        _replyTo.Tell(_received);
                });
            }
        }

        private ActorSystem _system = null!;
        private IActorRef _actor = null!;
        private Envelope[] _batch = null!;

        [Params(8, 1024, 8192)]
        public int Messages { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            _system = ActorSystem.Create("UnstashAll");
            _actor = _system.ActorOf(Props.Create<BatchActor>());
            _batch = Enumerable.Range(0, Messages).Select(i => new Envelope(i, _system.DeadLetters)).ToArray();
        }

        // Includes filling the stash, prepending to the mailbox and draining in FIFO order.
        [Benchmark]
        public Task<int> UnstashBatch() => _actor.Ask<int>(_batch, TimeSpan.FromSeconds(15));

        [GlobalCleanup]
        public Task Cleanup() => _system.Terminate();
    }
}
