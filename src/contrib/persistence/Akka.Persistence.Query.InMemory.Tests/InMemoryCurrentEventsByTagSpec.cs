//-----------------------------------------------------------------------
// <copyright file="InMemoryCurrentEventsByTagSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Akka.Configuration;
using Akka.Persistence.TCK.Query;
using Akka.Persistence.Journal;
using Akka.Streams.Dsl;
using Xunit;

namespace Akka.Persistence.Query.InMemory.Tests
{
    public class InMemoryCurrentEventsByTagSpec : CurrentEventsByTagSpec
    {
        private const int MaxBufferSize = 4;
        private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

        private static Config Config() => ConfigurationFactory.ParseString(
                $$"""
                akka.loglevel = INFO
                akka.persistence.query.journal.inmem.max-buffer-size = {{MaxBufferSize}}
                akka.persistence.journal.inmem {
                    event-adapters {
                      color-tagger  = "{{typeof(ColorFruitTagger).FullName}}, {{typeof(ColorFruitTagger).Assembly.GetName().Name}}"
                    }
                    event-adapter-bindings = {
                      "System.String" = color-tagger
                    }
                }
                """)
            .WithFallback(InMemoryPersistenceSpecConfig.Config);

        public InMemoryCurrentEventsByTagSpec(ITestOutputHelper output) : 
            base(Config(), nameof(InMemoryCurrentEventsByTagSpec), output)
        {
            InMemoryPersistenceSpecConfig.EnsureThreadPoolWarmed();
            Persistence.Instance.Get(Sys); // Initialize persistence immediately
            ReadJournal = Sys.ReadJournalFor<InMemoryReadJournal>(InMemoryReadJournal.Identifier);
        }

        [Theory(DisplayName = "Current queries should emit the last event when it starts a new batch")]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_emit_last_event_at_batch_boundary(bool byTag)
        {
            var events = Enumerable.Range(1, MaxBufferSize + 1).Select(i => $"green-{i}").ToArray();
            await WriteAsync(events);

            var journal = (InMemoryReadJournal)ReadJournal;
            var results = await (byTag
                    ? journal.CurrentEventsByTag("green", NoOffset.Instance)
                    : journal.CurrentAllEvents(NoOffset.Instance))
                .Select(e => (string)e.Event)
                .RunWith(Sink.Seq<string>(), Materializer)
                .WaitAsync(_timeout);

            Assert.Equal(events, results);
        }

        [Theory(DisplayName = "Tag queries should resume after the first event's offset")]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_resume_tag_query_after_first_event(bool live)
        {
            await WriteAsync(["green-first", "green-second"]);
            var journal = (InMemoryReadJournal)ReadJournal;

            var first = await journal.CurrentEventsByTag("green", NoOffset.Instance)
                .RunWith(Sink.First<EventEnvelope>(), Materializer).WaitAsync(_timeout);
            Assert.Equal(new Sequence(0), first.Offset);

            var query = live
                ? journal.EventsByTag("green", first.Offset)
                : journal.CurrentEventsByTag("green", first.Offset);
            var resumed = await query.RunWith(Sink.First<EventEnvelope>(), Materializer).WaitAsync(_timeout);
            Assert.Equal("green-second", resumed.Event);
        }

        [Theory(DisplayName = "Replay stops at the captured high watermark after newer events have arrived")]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_honor_the_inclusive_end_of_a_query_batch(bool byTag)
        {
            await WriteAsync(["green-first", "green-later", "green-last"]);
            var journal = Persistence.Instance.Apply(Sys).JournalFor(null);
            var probe = CreateTestProbe();
            if (byTag)
            {
                probe.Send(journal, new MemoryJournal.ReplayTaggedMessages(0, 0, MaxBufferSize, "green", probe.Ref));
                Assert.Equal(0, (await probe.ExpectMsgAsync<MemoryJournal.ReplayedTaggedMessage>()).Offset);
                Assert.Equal(2, (await probe.ExpectMsgAsync<MemoryJournal.ReplayTaggedMessagesSuccess>()).HighestSequenceNr);
            }
            else
            {
                probe.Send(journal, new MemoryJournal.ReplayAllEvents(0, 0, long.MaxValue, probe.Ref));
                Assert.Equal(0, (await probe.ExpectMsgAsync<MemoryJournal.ReplayedEvent>()).Offset);
                Assert.Equal(2, (await probe.ExpectMsgAsync<MemoryJournal.EventReplaySuccess>()).HighestSequenceNr);
            }
        }

        private async Task WriteAsync(string[] events)
        {
            var writer = Sys.ActorOf(InMemoryPersistenceSpecConfig.Writer.Props("green-writer"));
            foreach (var evt in events)
            {
                writer.Tell(evt, TestActor);
                await ExpectMsgAsync(evt, _timeout);
            }
        }

        protected override bool SupportsTagsInEventEnvelope => true;
    }
}
