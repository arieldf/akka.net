//-----------------------------------------------------------------------
// <copyright file="InboxSharedDeadlineSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Threading.Tasks;
using Akka.Actor;
using Xunit;

namespace Akka.Tests.Actor;

public sealed class InboxSharedDeadlineSpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public InboxSharedDeadlineSpec(ITestOutputHelper output) : base(output: output)
    {
    }

    [Theory(DisplayName = "Every inbox client sharing a deadline gets its own reply or timeout")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_ExpireEachWaitingClient_When_DeadlinesCoincide(bool deliverFirst)
    {
        using var inbox = Inbox.Create(Sys);
        var deadline = Sys.Scheduler.MonotonicClock + TimeSpan.FromMilliseconds(250);
        var first = inbox.Receiver.Ask<string>(new Get(deadline), Timeout);
        var second = inbox.Receiver.Ask<string>(new Select(deadline, _ => true), Timeout);
        if (deliverFirst)
        {
            inbox.Receiver.Tell("first");
            Assert.Equal("first", await first);
        }
        else
        {
            await Assert.ThrowsAsync<TimeoutException>(() => first);
        }

        // An Ask timeout would indicate that the inbox lost the second request.
        await Assert.ThrowsAsync<TimeoutException>(() => second);
    }
}
