//-----------------------------------------------------------------------
// <copyright file="ProducerObjectPayloadSpec.cs" company="Akka.NET Project">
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

public sealed class ProducerObjectPayloadSpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public ProducerObjectPayloadSpec(ITestOutputHelper output) : base(output: output)
    {
    }

    [Fact(DisplayName = "An object producer handles control messages between differently typed payloads")]
    public async Task Should_ProcessDemandAndConfirmation_When_PayloadTypeIsObject()
    {
        var controller = Sys.ActorOf(ProducerController.Create<object>(Sys, "p", Option<Props>.None));
        var receiver = CreateTestProbe();
        controller.Tell(new ProducerController.Start<object>(TestActor));
        controller.Tell(new ProducerController.RegisterConsumer<object>(receiver.Ref));

        var initial = await ExpectMsgAsync<ProducerController.RequestNext<object>>(Timeout);
        initial.SendNextTo.Tell("first");
        var sent = await receiver.ExpectMsgAsync<ConsumerController.SequencedMessage<object>>(Timeout);
        Assert.Equal("first", sent.Message.Message);

        controller.Tell(new ProducerController.Request(1, 10, true, false));
        var next = await ExpectMsgAsync<ProducerController.RequestNext<object>>(Timeout);
        Assert.Equal(2, next.CurrentSeqNr);
        var replies = CreateTestProbe();
        next.AskNextTo(new ProducerController.MessageWithConfirmation<object>(42, replies.Ref));
        var second = await receiver.ExpectMsgAsync<ConsumerController.SequencedMessage<object>>(Timeout);
        Assert.Equal(42, second.Message.Message);
        controller.Tell(new ProducerController.Ack(2));
        await replies.ExpectMsgAsync(2L, Timeout);
        Sys.Stop(controller);
    }
}
