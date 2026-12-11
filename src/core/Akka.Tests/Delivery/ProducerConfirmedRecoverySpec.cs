//-----------------------------------------------------------------------
// <copyright file="ProducerConfirmedRecoverySpec.cs" company="Akka.NET Project">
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

public sealed class ProducerConfirmedRecoverySpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public ProducerConfirmedRecoverySpec(ITestOutputHelper output) : base(output: output)
    {
    }

    [Fact(DisplayName = "A fully confirmed durable producer resumes at the next stored sequence number")]
    public async Task Should_DispatchNextMessage_When_AllRecoveredMessagesWereConfirmed()
    {
        var state = DurableProducerQueue.State<string>.Empty
            .AddMessageSent(new DurableProducerQueue.MessageSent<string>(1, "first", false, "", 1))
            .AddConfirmed(1, "", 2);
        var queue = TestDurableProducerQueue.CreateProps(TimeSpan.Zero, state, _ => false);
        var controller = Sys.ActorOf(ProducerController.Create<string>(Sys, "p", queue));
        var receiver = CreateTestProbe();
        controller.Tell(new ProducerController.Start<string>(TestActor));
        controller.Tell(new ProducerController.RegisterConsumer<string>(receiver.Ref));

        var next = await ExpectMsgAsync<ProducerController.RequestNext<string>>(Timeout);
        Assert.Equal(2, next.CurrentSeqNr);
        Assert.Equal(1, next.ConfirmedSeqNr);

        var replies = CreateTestProbe();
        next.AskNextTo(new ProducerController.MessageWithConfirmation<string>("next", replies.Ref));
        await replies.ExpectMsgAsync(2L, Timeout);
        var sent = await receiver.ExpectMsgAsync<ConsumerController.SequencedMessage<string>>(Timeout);
        Assert.True(sent.First);
        Assert.Equal(2, sent.SeqNr);
        Assert.Equal("next", sent.Message.Message);

        controller.Tell(new ProducerController.Request(2, 10, true, false));
        var following = await ExpectMsgAsync<ProducerController.RequestNext<string>>(Timeout);
        Assert.Equal(3, following.CurrentSeqNr);
        Assert.Equal(2, following.ConfirmedSeqNr);
        Sys.Stop(controller);
    }
}
