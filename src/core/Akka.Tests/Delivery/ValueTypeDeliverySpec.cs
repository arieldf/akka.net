//-----------------------------------------------------------------------
// <copyright file="ValueTypeDeliverySpec.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Delivery;
using Akka.Util;
using Xunit;

namespace Akka.Tests.Delivery;

public sealed class ValueTypeDeliverySpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public ValueTypeDeliverySpec(ITestOutputHelper output) : base(output: output)
    {
    }

    [Theory(DisplayName = "Chunking preserves value types through producer and consumer controllers")]
    [InlineData(0, 64)]
    [InlineData(42, 64)]
    [InlineData(12345678, 1)]
    public async Task Should_DeliverOriginalValue_When_ChunkingIntegers(int value, int chunkSize)
    {
        var settings = ProducerController.Settings.Create(Sys) with { ChunkLargeMessagesBytes = chunkSize };
        var consumer = Sys.ActorOf(ConsumerController.Create<int>(Sys, Option<IActorRef>.None));
        var producer = Sys.ActorOf(ProducerController.Create<int>(Sys, "int", Option<Props>.None, settings));
        var destination = CreateTestProbe();
        consumer.Tell(new ConsumerController.Start<int>(destination.Ref));
        producer.Tell(new ProducerController.Start<int>(TestActor));
        consumer.Tell(new ConsumerController.RegisterToProducerController<int>(producer));

        var next = await ExpectMsgAsync<ProducerController.RequestNext<int>>(Timeout);
        next.SendNextTo.Tell(value);
        var delivered = await destination.ExpectMsgAsync<ConsumerController.Delivery<int>>(Timeout);
        Assert.Equal(value, delivered.Message);
        Assert.Equal(chunkSize == 1, delivered.SeqNr > 1);
        delivered.ConfirmTo.Tell(ConsumerController.Confirmed.Instance);
        Sys.Stop(producer);
        Sys.Stop(consumer);
    }
}
