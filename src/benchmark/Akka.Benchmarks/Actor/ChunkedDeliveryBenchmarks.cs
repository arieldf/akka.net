//-----------------------------------------------------------------------
// <copyright file="ChunkedDeliveryBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Threading.Channels;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.Configuration;
using Akka.Delivery;
using Akka.Util;
using BenchmarkDotNet.Attributes;

namespace Akka.Benchmarks.Actor;

/// <summary>Delivers one byte array through local producer and consumer controllers with 1 KiB chunks.</summary>
[Config(typeof(MicroBenchmarkConfig))]
public class ChunkedDeliveryBenchmarks
{
    private const int ChunkSize = 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private readonly Channel<IActorRef> _requests = Channel.CreateUnbounded<IActorRef>();
    private readonly Channel<byte[]> _received = Channel.CreateUnbounded<byte[]>();
    private ActorSystem _system = null!;
    private byte[] _payload = null!;

    [Params(1, 32, 256)]
    public int ChunkCount { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        _system = ActorSystem.Create("Delivery", ConfigurationFactory.ParseString($$"""
            akka.reliable-delivery.producer-controller.chunk-large-messages = {{ChunkSize}}b
            akka.loglevel = OFF
            akka.stdout-loglevel = OFF
            """));
        _payload = new byte[ChunkCount * ChunkSize];
        new Random(47).NextBytes(_payload);

        var producer = _system.ActorOf(ProducerController.Create<byte[]>(_system, "p", Option<Props>.None));
        var consumer = _system.ActorOf(ConsumerController.Create<byte[]>(_system, Option<IActorRef>.None));
        var endpoints = _system.ActorOf(Props.Create(() => new Endpoints(_requests, _received)));
        producer.Tell(new ProducerController.Start<byte[]>(endpoints));
        consumer.Tell(new ConsumerController.Start<byte[]>(endpoints));
        consumer.Tell(new ConsumerController.RegisterToProducerController<byte[]>(producer));
        await Deliver();
    }

    [Benchmark]
    public async Task Deliver()
    {
        var sendTo = await _requests.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        sendTo.Tell(_payload);
        var received = await _received.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        if (!received.AsSpan().SequenceEqual(_payload))
            throw new InvalidOperationException("The delivered payload differs from the original.");
    }

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    private sealed class Endpoints : ReceiveActor
    {
        public Endpoints(Channel<IActorRef> requests, Channel<byte[]> received)
        {
            Receive<ProducerController.RequestNext<byte[]>>(request => requests.Writer.TryWrite(request.SendNextTo));
            Receive<ConsumerController.Delivery<byte[]>>(delivery =>
            {
                delivery.ConfirmTo.Tell(ConsumerController.Confirmed.Instance);
                received.Writer.TryWrite(delivery.Message);
            });
        }
    }
}
