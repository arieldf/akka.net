//-----------------------------------------------------------------------
// <copyright file="ProducerFirstRetrySpec.cs" company="Akka.NET Project">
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

public sealed class ProducerFirstRetrySpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public ProducerFirstRetrySpec(ITestOutputHelper output) : base(Akka.TestKit.Configs.TestConfigs.TestSchedulerConfig, output: output)
    {
    }

    [Theory(DisplayName = "The producer keeps retrying the first message until the consumer confirms it")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_ResendUntilConfirmed_When_FirstAttemptsAreLost(bool recover)
    {
        var scheduler = Assert.IsType<Akka.TestKit.TestScheduler>(Sys.Scheduler);
        var interval = TimeSpan.FromSeconds(1);
        var settings = ProducerController.Settings.Create(Sys) with { DurableQueueResendFirstInterval = interval };
        var queue = Option<Props>.None;
        if (recover)
        {
            var state = DurableProducerQueue.State<string>.Empty
                .AddMessageSent(new DurableProducerQueue.MessageSent<string>(1, "first", false, "", 1));
            queue = TestDurableProducerQueue.CreateProps(TimeSpan.Zero, state, _ => false);
        }
        var controller = Sys.ActorOf(ProducerController.Create<string>(Sys, "p", queue, settings));
        var receiver = CreateTestProbe();
        controller.Tell(new ProducerController.Start<string>(TestActor));
        controller.Tell(new ProducerController.RegisterConsumer<string>(receiver.Ref));
        if (!recover)
        {
            var next = await ExpectMsgAsync<ProducerController.RequestNext<string>>(Timeout);
            next.SendNextTo.Tell("first");
        }

        var first = await receiver.ExpectMsgAsync<ConsumerController.SequencedMessage<string>>(Timeout);
        Assert.True(first.First);
        for (var i = 0; i < 2; i++)
        {
            scheduler.Advance(interval);
            await receiver.ExpectMsgAsync(first, Timeout);
        }

        controller.Tell(new ProducerController.Request(1, 10, true, false));
        await ExpectMsgAsync<ProducerController.RequestNext<string>>(Timeout);
        scheduler.Advance(interval);
        await receiver.ExpectNoMsgAsync(TimeSpan.FromMilliseconds(100));
        Sys.Stop(controller);
    }
}
