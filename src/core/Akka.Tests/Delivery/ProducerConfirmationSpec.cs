//-----------------------------------------------------------------------
// <copyright file="ProducerConfirmationSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Delivery;
using Xunit;

namespace Akka.Tests.Delivery;

public sealed class ProducerConfirmationSpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public ProducerConfirmationSpec(ITestOutputHelper output) : base(output: output)
    {
    }

    [Fact(DisplayName = "A new consumer and stale acknowledgements preserve the highest durable confirmation")]
    public async Task Should_ReportHighestConfirmation_When_NewConsumerStartsFromZero()
    {
        var state = DurableProducerQueue.State<string>.Empty
            .AddMessageSent(new DurableProducerQueue.MessageSent<string>(1, "first", false, "", 1))
            .AddConfirmed(1, "", 2)
            .AddMessageSent(new DurableProducerQueue.MessageSent<string>(2, "pending", false, "", 3));
        var queue = TestDurableProducerQueue.CreateProps(TimeSpan.Zero, state, _ => false);
        var controller = Sys.ActorOf(ProducerController.Create<string>(Sys, "p", queue));
        var receiver = CreateTestProbe();
        controller.Tell(new ProducerController.Start<string>(TestActor));
        controller.Tell(new ProducerController.RegisterConsumer<string>(receiver.Ref));

        var replay = await receiver.ExpectMsgAsync<ConsumerController.SequencedMessage<string>>(Timeout);
        Assert.Equal(2, replay.SeqNr);
        controller.Tell(new ProducerController.Request(0, 10, true, false));
        var next = await ExpectMsgAsync<ProducerController.RequestNext<string>>(Timeout);
        Assert.Equal(3, next.CurrentSeqNr);
        Assert.Equal(1, next.ConfirmedSeqNr);

        controller.Tell(new ProducerController.Ack(0));
        next.SendNextTo.Tell("next");
        var following = await ExpectMsgAsync<ProducerController.RequestNext<string>>(Timeout);
        Assert.Equal(4, following.CurrentSeqNr);
        Assert.Equal(1, following.ConfirmedSeqNr);
        Sys.Stop(controller);
    }
}
