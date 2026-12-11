//-----------------------------------------------------------------------
// <copyright file="PersistenceIdsRequestSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Configuration;
using Akka.Persistence.Journal;
using Akka.Streams;
using Akka.Streams.Dsl;
using Akka.Streams.TestKit;
using Xunit;

namespace Akka.Persistence.Query.InMemory.Tests;

public sealed class PersistenceIdsRequestSpec : Akka.TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private readonly InMemoryReadJournal _readJournal;

    private sealed record PendingRequest(IActorRef Sender, MemoryJournal.SelectCurrentPersistenceIds Query);

    private sealed class ControlledJournal : MemoryJournal
    {
        protected override bool ReceivePluginInternal(object message)
        {
            if (message is not SelectCurrentPersistenceIds query)
                return base.ReceivePluginInternal(message);

            Context.System.EventStream.Publish(new PendingRequest(Sender, query));
            return true;
        }
    }

    public PersistenceIdsRequestSpec(ITestOutputHelper output)
        : base(ConfigurationFactory.ParseString($$"""
            akka.persistence.journal.inmem.class = "{{typeof(ControlledJournal).AssemblyQualifiedName}}"
            akka.persistence.query.journal.inmem.refresh-interval = 50ms
            """).WithFallback(InMemoryPersistenceSpecConfig.Config), output: output)
    {
        Sys.EventStream.Subscribe(TestActor, typeof(PendingRequest));
        Persistence.Instance.Get(Sys);
        _readJournal = Sys.ReadJournalFor<InMemoryReadJournal>(InMemoryReadJournal.Identifier);
    }

    private Task ExpectUnregisteredAsync(IActorRef sender)
    {
        var provider = ((ExtendedActorSystem)Sys).Provider;
        return AwaitAssertAsync(() => Assert.NotSame(sender, provider.ResolveActorRef(sender.Path)), Timeout);
    }

    [Fact(DisplayName = "Should_release_the_request_When_current_query_completes")]
    public async Task Should_release_the_request_When_current_query_completes()
    {
        var result = _readJournal.CurrentPersistenceIds().RunWith(Sink.Seq<string>(), Sys.Materializer());
        var pending = await ExpectMsgAsync<PendingRequest>(Timeout);
        pending.Query.ReplyTo.Tell(new MemoryJournal.CurrentPersistenceIds(["id"], 1));
        Assert.Equal("id", Assert.Single(await result.WaitAsync(Timeout)));
        await ExpectUnregisteredAsync(pending.Sender);
    }

    [Fact(DisplayName = "Should_release_both_requests_When_current_query_retries_a_failure")]
    public async Task Should_release_both_requests_When_current_query_retries_a_failure()
    {
        var result = _readJournal.CurrentPersistenceIds().RunWith(Sink.Seq<string>(), Sys.Materializer());
        var first = await ExpectMsgAsync<PendingRequest>(Timeout);
        first.Query.ReplyTo.Tell(new Status.Failure(new InvalidOperationException("try again")));

        var retry = await ExpectMsgAsync<PendingRequest>(Timeout);
        await ExpectUnregisteredAsync(first.Sender);
        retry.Query.ReplyTo.Tell(new MemoryJournal.CurrentPersistenceIds([], 0));
        Assert.Empty(await result.WaitAsync(Timeout));
        await ExpectUnregisteredAsync(retry.Sender);
    }

    [Fact(DisplayName = "Should_release_pending_requests_When_live_query_polls_then_cancels")]
    public async Task Should_release_pending_requests_When_live_query_polls_then_cancels()
    {
        var probe = _readJournal.PersistenceIds().RunWith(this.SinkProbe<string>(), Sys.Materializer());
        probe.Request(2);
        var first = await ExpectMsgAsync<PendingRequest>(Timeout);
        first.Query.ReplyTo.Tell(new MemoryJournal.CurrentPersistenceIds(["id"], 1));
        await probe.ExpectNextAsync("id", Timeout);
        await ExpectUnregisteredAsync(first.Sender);

        var second = await ExpectMsgAsync<PendingRequest>(Timeout);
        Assert.Equal(1, second.Query.Offset);
        Assert.Same(second.Sender, ((ExtendedActorSystem)Sys).Provider.ResolveActorRef(second.Sender.Path));
        await probe.CancelAsync();
        await ExpectUnregisteredAsync(second.Sender);
    }
}
