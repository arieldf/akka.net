//-----------------------------------------------------------------------
// <copyright file="InboxExpiredReceiveSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Threading.Tasks;
using Akka.Actor;
using Xunit;

namespace Akka.Tests.Actor;

public sealed class InboxExpiredReceiveSpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public InboxExpiredReceiveSpec(ITestOutputHelper output) : base(output: output)
    {
    }

    [Fact(DisplayName = "An expired inbox receive leaves the next message available")]
    public async Task Should_KeepNextMessage_When_ReceiveExpires()
    {
        using var inbox = Inbox.Create(Sys);
        var expired = inbox.ReceiveAsync(TimeSpan.FromMilliseconds(30));
        await Assert.ThrowsAsync<TimeoutException>(() => expired.WaitAsync(Timeout));
        Assert.True(expired.IsFaulted);
        inbox.Receiver.Tell("first");
        inbox.Receiver.Tell("second");
        Assert.Equal("first", await inbox.ReceiveAsync(Timeout).WaitAsync(Timeout));
        Assert.Equal("second", await inbox.ReceiveAsync(Timeout).WaitAsync(Timeout));
    }

    [Fact(DisplayName = "A shorter inbox timeout preserves earlier clients waiting for a match")]
    public async Task Should_PreservePendingReceives_When_LaterQueryExpiresFirst()
    {
        using var inbox = Inbox.Create(Sys);
        var selected = inbox.Receiver.Ask<string>(new Select(Sys.Scheduler.MonotonicClock + Timeout,
            value => value is "match"), Timeout);
        var pending = inbox.ReceiveAsync(Timeout);
        var expired = inbox.ReceiveAsync(TimeSpan.FromMilliseconds(30));
        await Assert.ThrowsAsync<TimeoutException>(() => expired.WaitAsync(Timeout));
        Assert.True(expired.IsFaulted);
        inbox.Receiver.Tell("other");
        inbox.Receiver.Tell("match");
        Assert.Equal("other", await pending.WaitAsync(Timeout));
        Assert.Equal("match", await selected);
    }
}
