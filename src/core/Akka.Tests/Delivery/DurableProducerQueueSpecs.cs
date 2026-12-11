//-----------------------------------------------------------------------
// <copyright file="DurableProducerQueueSpecs.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Linq;
using System.Text;
using Akka.Delivery.Internal;
using FluentAssertions;
using Xunit;
using static Akka.Delivery.DurableProducerQueue;

namespace Akka.Tests.Delivery;

public class DurableProducerQueueSpecs
{
    [Fact(DisplayName = "Should_preserve_confirmation_semantics_When_draining_an_ordered_queue")]
    public void Should_preserve_confirmation_semantics_When_draining_an_ordered_queue()
    {
        var state = State<string>.Empty;
        for (var i = 1; i <= 100; i++)
            state = state.AddMessageSent(new MessageSent<string>(i, "msg", true, i % 2 == 0 ? "a" : "b", i));

        var expected = state;
        // Include a qualifier mismatch, cumulative confirmations, and late and repeated confirmations.
        foreach (var (seqNr, qualifier) in new[] { (1, "a"), (1, "b"), (8, "a"), (3, "b"), (3, "b") })
        {
            expected = expected.AddConfirmed(seqNr, qualifier, seqNr + 1);
            state = state.AddConfirmedInOrder(seqNr, qualifier, seqNr + 1);
            Assert.Equal(expected, state);
        }

        foreach (var sent in state.Unconfirmed)
        {
            expected = expected.AddConfirmed(sent.SeqNr, sent.ConfirmationQualifier, 100);
            state = state.AddConfirmedInOrder(sent.SeqNr, sent.ConfirmationQualifier, 100);
            Assert.Equal(expected, state);
        }

        Assert.Empty(state.Unconfirmed);
        Assert.Equal(expected.AddConfirmed(100, "a", 101), state.AddConfirmedInOrder(100, "a", 101));
    }

    [Fact(DisplayName = "Should_remove_all_matching_entries_When_public_state_is_unordered")]
    public void Should_remove_all_matching_entries_When_public_state_is_unordered()
    {
        var state = State<string>.Empty
            .AddMessageSent(new MessageSent<string>(2, "first", true, "a", 0))
            .AddMessageSent(new MessageSent<string>(1, "second", true, "a", 0))
            .AddMessageSent(new MessageSent<string>(2, "duplicate", true, "a", 0));

        Assert.Empty(state.AddConfirmed(2, "a", 10).Unconfirmed);
    }

    [Fact]
    public void DurableProducerQueueState_must_addMessageSent()
    {
        var state1 = State<string>.Empty.AddMessageSent(new MessageSent<string>(1, "a", false, "", 0));
        state1.Unconfirmed.Count.Should().Be(1);
        state1.Unconfirmed.First().Message.Equals("a").Should().BeTrue();
        state1.CurrentSeqNr.Should().Be(2);

        var state2 = state1.AddMessageSent(new MessageSent<string>(2, "b", false, "", 0));
        state2.Unconfirmed.Count.Should().Be(2);
        state2.Unconfirmed.Last().Message.Equals("b").Should().BeTrue();
        state2.CurrentSeqNr.Should().Be(3);
    }

    [Fact]
    public void DurableProducerQueueState_must_confirm()
    {
        var state1 = State<string>.Empty.AddMessageSent(new MessageSent<string>(1, "a", false, "", 0))
            .AddMessageSent(new MessageSent<string>(2, "b", false, "", 0));
        var state2 = state1.AddConfirmed(1L, "", 0);
        state2.Unconfirmed.Count.Should().Be(1);
        state2.Unconfirmed.First().Message.Equals("b").Should().BeTrue();
        state2.CurrentSeqNr.Should().Be(3);
    }

    [Fact]
    public void DurableProducerQueueState_must_filterPartiallyStoredChunkedMessages()
    {
        var state1 = State<string>.Empty.AddMessageSent(MessageSent<string>.FromChunked(1,
                new ChunkedMessage(Encoding.UTF8.GetBytes("a").AsMemory(), true, true, 20, ""), false, "", 0))
            .AddMessageSent(MessageSent<string>.FromChunked(2,
                new ChunkedMessage(Encoding.UTF8.GetBytes("b").AsMemory(), true, false, 20, ""), false, "", 0))
            .AddMessageSent(MessageSent<string>.FromChunked(3,
                new ChunkedMessage(Encoding.UTF8.GetBytes("c").AsMemory(), false, false, 20, ""), false, "", 0));
        // last chunk was never stored

        var state2 = state1.CleanUpPartialChunkedMessages();
        state2.Unconfirmed.Count.Should().Be(1);
        state2.Unconfirmed.First().Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("a"));
        state2.CurrentSeqNr.Should().Be(2);

        // replace the 2 incomplete chunks with complete ones
        var state3 = state1.AddMessageSent(MessageSent<string>.FromChunked(2,
                new ChunkedMessage(Encoding.UTF8.GetBytes("d").AsMemory(), true, false, 20, ""), false, "", 0))
            .AddMessageSent(MessageSent<string>.FromChunked(3,
                new ChunkedMessage(Encoding.UTF8.GetBytes("e").AsMemory(), false, true, 20, ""), false, "", 0));

        var state4 = state3.CleanUpPartialChunkedMessages();
        state4.Unconfirmed.Count.Should().Be(3);
        state4.Unconfirmed.First().Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("a"));
        state4.Unconfirmed[1].Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("d"));
        state4.Unconfirmed[2].Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("e"));

        var state5 = state3.AddMessageSent(MessageSent<string>.FromChunked(4,
                new ChunkedMessage(Encoding.UTF8.GetBytes("f").AsMemory(), true, false, 20, ""), false, "", 0))
            .AddMessageSent(MessageSent<string>.FromChunked(5,
                new ChunkedMessage(Encoding.UTF8.GetBytes("g").AsMemory(), false, false, 20, ""), false, "", 0))
            .AddMessageSent(MessageSent<string>.FromChunked(4,
                new ChunkedMessage(Encoding.UTF8.GetBytes("h").AsMemory(), true, true, 20, ""), false, "", 0))
            .AddMessageSent(MessageSent<string>.FromChunked(5,
                new ChunkedMessage(Encoding.UTF8.GetBytes("i").AsMemory(), true, false, 20, ""), false, "", 0))
            .AddMessageSent(MessageSent<string>.FromChunked(6,
                new ChunkedMessage(Encoding.UTF8.GetBytes("j").AsMemory(), false, false, 20, ""), false, "", 0));

        var state6 = state5.CleanUpPartialChunkedMessages();
        state6.Unconfirmed.Count.Should().Be(4);
        state6.Unconfirmed.First().Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("a"));
        state6.Unconfirmed[1].Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("d"));
        state6.Unconfirmed[2].Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("e"));
        state6.Unconfirmed[3].Message.Chunk!.Value.SerializedMessage.ToArray()
            .Should().Equal(Encoding.UTF8.GetBytes("h"));
        state6.CurrentSeqNr.Should().Be(5);
    }
}
