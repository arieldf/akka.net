//-----------------------------------------------------------------------
// <copyright file="FilteredEventsByPersistenceIdSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Configuration;
using Akka.Persistence.Journal;
using Akka.Streams;
using Akka.Streams.Dsl;
using Akka.Streams.TestKit;
using Xunit;

namespace Akka.Persistence.Query.InMemory.Tests;

public sealed class FilteredEventsByPersistenceIdSpec : Akka.TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private const string Id = "filtered";
    private readonly InMemoryReadJournal _readJournal;
    private readonly IActorRef _writer;

    private sealed class Adapter : IReadEventAdapter
    {
        public IEventSequence FromJournal(object evt, string manifest) => evt switch
        {
            "skip" => EventSequence.Empty,
            "twice" => EventSequence.Create("first", "second"),
            _ => EventSequence.Single(evt)
        };
    }

    public FilteredEventsByPersistenceIdSpec(ITestOutputHelper output)
        : base(ConfigurationFactory.ParseString($$"""
            akka.persistence.query.journal.inmem.refresh-interval = 50ms
            akka.persistence.query.journal.inmem.max-buffer-size = 2
            akka.persistence.journal.inmem {
                event-adapters.filter = "{{typeof(Adapter).AssemblyQualifiedName}}"
                event-adapter-bindings."System.String" = filter
            }
            """).WithFallback(InMemoryPersistenceSpecConfig.Config), output: output)
    {
        Persistence.Instance.Get(Sys);
        _readJournal = Sys.ReadJournalFor<InMemoryReadJournal>(InMemoryReadJournal.Identifier);
        _writer = Sys.ActorOf(InMemoryPersistenceSpecConfig.Writer.Props(Id));
    }

    private async Task WriteAsync(params string[] events)
    {
        foreach (var evt in events)
        {
            _writer.Tell(evt, TestActor);
            await ExpectMsgAsync(evt, Timeout);
        }
    }

    [Fact(DisplayName = "Should_scan_each_page_When_adapters_filter_and_expand_events")]
    public async Task Should_scan_each_page_When_adapters_filter_and_expand_events()
    {
        await WriteAsync("skip", "skip", "twice", "skip", "skip", "skip", "visible", "skip", "skip", "skip");

        var events = await _readJournal.CurrentEventsByPersistenceId(Id, 0, long.MaxValue)
            .RunWith(Sink.Seq<EventEnvelope>(), Sys.Materializer()).WaitAsync(Timeout);

        Assert.Equal(new long[] { 3, 3, 7 }, events.Select(e => e.SequenceNr));
        Assert.Equal(new object[] { "first", "second", "visible" }, events.Select(e => e.Event));
    }

    [Fact(DisplayName = "Should_reach_a_later_event_When_the_middle_page_is_fully_filtered")]
    public async Task Should_reach_a_later_event_When_the_middle_page_is_fully_filtered()
    {
        await WriteAsync("before", "a", "b", "skip", "skip", "c", "after");

        var events = await _readJournal.CurrentEventsByPersistenceId(Id, 2, 6)
            .RunWith(Sink.Seq<EventEnvelope>(), Sys.Materializer()).WaitAsync(Timeout);

        Assert.Equal(new long[] { 2, 3, 6 }, events.Select(e => e.SequenceNr));
    }

    [Fact(DisplayName = "Should_honor_the_upper_bound_When_the_first_page_was_deleted")]
    public async Task Should_honor_the_upper_bound_When_the_first_page_was_deleted()
    {
        await WriteAsync("a", "b", "skip", "c", "skip", "d");
        Persistence.Instance.Get(Sys).JournalFor("").Tell(new DeleteMessagesTo(Id, 2, TestActor));
        await ExpectMsgAsync<DeleteMessagesSuccess>(Timeout);

        var events = await _readJournal.CurrentEventsByPersistenceId(Id, 1, 5)
            .RunWith(Sink.Seq<EventEnvelope>(), Sys.Materializer()).WaitAsync(Timeout);

        Assert.Equal(4L, Assert.Single(events).SequenceNr);
    }

    [Fact(DisplayName = "Should_poll_for_new_writes_When_a_live_page_is_partly_full")]
    public async Task Should_poll_for_new_writes_When_a_live_page_is_partly_full()
    {
        await WriteAsync("a");
        var probe = _readJournal.EventsByPersistenceId(Id, 1, 5)
            .RunWith(this.SinkProbe<EventEnvelope>(), Sys.Materializer());
        var first = await probe.Request(3).ExpectNextAsync(Timeout);
        Assert.Equal(1L, first.SequenceNr);

        await WriteAsync("b", "skip", "skip", "skip", "beyond");
        var second = await probe.ExpectNextAsync(Timeout);
        Assert.Equal(2L, second.SequenceNr);
        await probe.ExpectCompleteAsync().WaitAsync(Timeout);
    }
}
