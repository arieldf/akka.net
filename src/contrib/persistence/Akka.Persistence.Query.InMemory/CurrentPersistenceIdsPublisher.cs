//-----------------------------------------------------------------------
// <copyright file="CurrentPersistenceIdsPublisher.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Event;
using Akka.Persistence.Journal;
using Akka.Streams.Actors;

namespace Akka.Persistence.Query.InMemory
{
    internal abstract class AbstractPersistenceIdsPublisher : ActorPublisher<string>, IWithUnboundedStash
    {
        private readonly IActorRef _journalRef;
        private readonly CancellationTokenSource _stopping = new();

        public IStash Stash { get; set; } = null!;

        protected AbstractPersistenceIdsPublisher(string writeJournalPluginId)
        {
            _journalRef = Persistence.Instance.Apply(Context.System).JournalFor(writeJournalPluginId);
        }

        protected void QueryIds(int offset)
            => _ = QueryIdsAsync(offset, Self, _stopping.Token);

        private async Task QueryIdsAsync(int offset, IActorRef publisher, CancellationToken cancellationToken)
        {
            try
            {
                // The journal replies to ReplyTo, which must be the temporary actor created by Ask.
                var result = await _journalRef.Ask<MemoryJournal.CurrentPersistenceIds>(
                    replyTo => new MemoryJournal.SelectCurrentPersistenceIds(offset, replyTo), null, cancellationToken)
                    .ConfigureAwait(false);
                publisher.Tell(result);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The publisher has stopped. No failure to retry.
            }
            catch (Exception ex)
            {
                publisher.Tell(new Status.Failure(ex));
            }
        }

        protected override void PostStop()
        {
            _stopping.Cancel();
            _stopping.Dispose();
            base.PostStop();
        }
    }

    internal sealed class CurrentPersistenceIdsPublisher : AbstractPersistenceIdsPublisher
    {
        public static Props Props(string writeJournalPluginId)
        {
            return Actor.Props.Create(() => new CurrentPersistenceIdsPublisher(writeJournalPluginId));
        }

        private readonly DeliveryBuffer<string> _buffer;
        private readonly ILoggingAdapter _log;

        public CurrentPersistenceIdsPublisher(string writeJournalPluginId) : base(writeJournalPluginId)
        {
            _buffer = new DeliveryBuffer<string>(OnNext);
            _log = Context.GetLogger();
        }

        protected override bool Receive(object message)
        {
            switch (message)
            {
                case Request _:
                    Become(Initializing);
                    QueryIds(0);
                    return true;
                
                case Cancel _:
                    Context.Stop(Self);
                    return true;
                
                default:
                    return false;
            }
        }

        private bool Initializing(object message)
        {
            switch (message)
            {
                case MemoryJournal.CurrentPersistenceIds current:
                    _buffer.AddRange(current.AllPersistenceIds);
                    _buffer.DeliverBuffer(TotalDemand);

                    if (_buffer.IsEmpty)
                    {
                        OnCompleteThenStop();
                        return true;
                    }

                    Become(Active);
                    Stash.UnstashAll();
                    return true;
                
                case Cancel _:
                    Context.Stop(Self);
                    return true;
                
                case Status.Failure msg:
                    if (msg.Cause is AskTimeoutException e)
                    {
                        _log.Info(e, "Current persistence id query timed out, retrying");
                    }
                    else
                    {
                        _log.Info(msg.Cause, "Current persistence id query failed, retrying");
                    }
                    
                    QueryIds(0);
                    return true;
                    
                default:
                    Stash.Stash();
                    return true;
            }
        }

        private bool Active(object message)
        {
            switch (message)
            {
                case MemoryJournal.CurrentPersistenceIds _:
                    // Ignore duplicate CurrentPersistenceIds response
                    return true;
                
                case Request _:
                    _buffer.DeliverBuffer(TotalDemand);
                    if (_buffer.IsEmpty)
                        OnCompleteThenStop();
                    return true;
                
                case Cancel _:
                    Context.Stop(Self);
                    return true;
                
                default:
                    return false;
            }
        }
    }
    
    internal sealed class LivePersistenceIdsPublisher : AbstractPersistenceIdsPublisher
    {
        private sealed class Continue
        {
            public static readonly Continue Instance = new();

            private Continue() { }
        }

        public static Props Props(TimeSpan refreshInterval, string writeJournalPluginId)
        {
            return Actor.Props.Create(() => new LivePersistenceIdsPublisher(refreshInterval, writeJournalPluginId));
        }

        private int _lastOrderingOffset;

        // Each poll returns the ids that wrote since the last offset, which includes ids already emitted
        // when those actors persist again, so remember every id this stream has emitted.
        private readonly HashSet<string> _emittedIds = new();
        private readonly ICancelable _tickCancelable;
        private readonly DeliveryBuffer<string> _buffer;
        private readonly ILoggingAdapter _log;

        public LivePersistenceIdsPublisher(TimeSpan refreshInterval, string writeJournalPluginId) : base(writeJournalPluginId)
        {
            _log = Context.GetLogger();
            _tickCancelable = Context.System.Scheduler.ScheduleTellRepeatedlyCancelable(
                refreshInterval, 
                refreshInterval, 
                Self, 
                Continue.Instance, 
                Self);
            _buffer = new DeliveryBuffer<string>(OnNext);
        }

        protected override void PostStop()
        {
            _tickCancelable.Cancel();
            base.PostStop();
        }

        protected override bool Receive(object message)
        {
            switch (message)
            {
                case Request _:
                    Become(Waiting);
                    QueryIds(_lastOrderingOffset);
                    return true;
                
                case Continue _:
                    return true;
                
                case Cancel _:
                    Context.Stop(Self);
                    return true;
                
                default:
                    return false;
            }
        }

        private bool Waiting(object message)
        {
            switch (message)
            {
                case MemoryJournal.CurrentPersistenceIds current:
                    _lastOrderingOffset = current.HighestOrderingNumber;
                    _buffer.AddRange(current.AllPersistenceIds.Where(id => _emittedIds.Add(id)));
                    _buffer.DeliverBuffer(TotalDemand);

                    Become(Active);
                    Stash.UnstashAll();
                    return true;
                
                case Continue _:
                    return true;
                
                case Cancel _:
                    Context.Stop(Self);
                    return true;
                
                case Status.Failure msg:
                    if (msg.Cause is AskTimeoutException e)
                    {
                        _log.Info(e, $"Current persistence id query timed out, retrying. Offset: {_lastOrderingOffset}");
                    }
                    else
                    {
                        _log.Info(msg.Cause, $"Current persistence id query failed, retrying. Offset: {_lastOrderingOffset}");
                    }
                    
                    Become(Active);
                    Stash.UnstashAll();
                    return true;
                    
                default:
                    Stash.Stash();
                    return true;
            }
        }

        private bool Active(object message)
        {
            switch (message)
            {
                case MemoryJournal.CurrentPersistenceIds _:
                    // Ignore duplicate CurrentPersistenceIds response
                    return true;
                
                case Request _:
                    _buffer.DeliverBuffer(TotalDemand);
                    return true;
                
                case Continue _:
                    Become(Waiting);
                    QueryIds(_lastOrderingOffset);
                    return true;
                
                case Cancel _:
                    Context.Stop(Self);
                    return true;
                
                case Status.Failure msg:
                    _log.Info(msg.Cause, "Unexpected failure received");
                    return true;
                
                default:
                    return false;
            }
        }
    }
}
