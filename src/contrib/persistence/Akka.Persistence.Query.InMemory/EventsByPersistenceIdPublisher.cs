//-----------------------------------------------------------------------
// <copyright file="EventsByPersistenceIdPublisher.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using Akka.Actor;
using Akka.Event;
using Akka.Streams.Actors;
using static Akka.Persistence.Query.InMemory.MemoryQueryJournalHelpers;

namespace Akka.Persistence.Query.InMemory
{
    internal static class EventsByPersistenceIdPublisher
    {
        [Serializable]
        public sealed class Continue
        {
            public static readonly Continue Instance = new();

            private Continue()
            {
            }
        }

        public static Props Props(string persistenceId, long fromSequenceNr, long toSequenceNr, TimeSpan? refreshDuration, int maxBufferSize, string writeJournalPluginId)
        {
            return refreshDuration.HasValue
                ? Actor.Props.Create(() => new LiveEventsByPersistenceIdPublisher(persistenceId, fromSequenceNr, toSequenceNr, maxBufferSize, writeJournalPluginId, refreshDuration.Value))
                : Actor.Props.Create(() => new CurrentEventsByPersistenceIdPublisher(persistenceId, fromSequenceNr, toSequenceNr, maxBufferSize, writeJournalPluginId));
        }
    }

    internal abstract class AbstractEventsByPersistenceIdPublisher : ActorPublisher<EventEnvelope>
    {
        private ILoggingAdapter? _log;

        protected readonly DeliveryBuffer<EventEnvelope> Buffer;
        protected readonly IActorRef JournalRef;
        protected long LastScannedSequenceNr { get; private set; }

        protected AbstractEventsByPersistenceIdPublisher(string persistenceId, long fromSequenceNr, long toSequenceNr, int maxBufferSize, string writeJournalPluginId)
        {
            PersistenceId = persistenceId;
            LastScannedSequenceNr = Math.Max(1L, fromSequenceNr) - 1;
            ToSequenceNr = toSequenceNr;
            MaxBufferSize = Math.Max(1, maxBufferSize);
            WriteJournalPluginId = writeJournalPluginId;
            Buffer = new DeliveryBuffer<EventEnvelope>(OnNext);

            JournalRef = Persistence.Instance.Apply(Context.System).JournalFor(writeJournalPluginId);
        }

        protected ILoggingAdapter Log => _log ??= Context.GetLogger();
        protected string PersistenceId { get; }
        protected long ToSequenceNr { get; set; }
        protected int MaxBufferSize { get; }
        protected string WriteJournalPluginId { get; }

        protected bool IsRangeComplete => LastScannedSequenceNr >= ToSequenceNr;
        protected bool IsTimeForReplay => (Buffer.IsEmpty || Buffer.Length <= MaxBufferSize / 2) && !IsRangeComplete;

        protected abstract void ReceiveIdleRequest();
        protected abstract void ReceiveRecoverySuccess(long highestSequenceNr);

        protected override bool Receive(object message)
        {
            return Init(message);
        }

        protected bool Init(object message)
        {
            switch (message)
            {
                case EventsByPersistenceIdPublisher.Continue:
                    // no-op
                    return true;
                case Request:
                    Replay();
                    return true;
                case Cancel:
                    Context.Stop(Self);
                    return true;
                default:
                    return false;
            }
        }

        protected bool Idle(object message)
        {
            switch (message)
            {
                case EventsByPersistenceIdPublisher.Continue _:
                    if (IsTimeForReplay) Replay();
                    return true;
                case Request _:
                    ReceiveIdleRequest();
                    return true;
                case Cancel _:
                    Context.Stop(Self);
                    return true;
                default:
                    return false;
            }
        }

        protected void Replay()
        {
            // The journal applies its limit before read adapters can drop or expand rows. Bound the
            // sequence range too, so a successful replay tells us exactly how far we have scanned.
            var limit = MaxBufferSize - Buffer.Length;
            var from = LastScannedSequenceNr + 1;
            var pageSize = Math.Min(limit, long.MaxValue - LastScannedSequenceNr);
            var through = Math.Min(ToSequenceNr, LastScannedSequenceNr + pageSize);
            Log.Debug("request replay for persistenceId [{0}] from [{1}] to [{2}] limit [{3}]", PersistenceId, from, through, limit);
            JournalRef.Tell(new ReplayMessages(from, through, limit, PersistenceId, Self));
            Context.Become(Replaying(through));
        }

        private Receive Replaying(long through)
        {
            return message =>
            {
                switch (message)
                {
                    case ReplayedMessage replayed:
                        Buffer.Add(PrepareEnventEnvelope(replayed.Persistent));
                        Buffer.DeliverBuffer(TotalDemand);
                        return true;

                    case RecoverySuccess success:
                        // A live query must leave room for future writes, even when the requested page is empty.
                        LastScannedSequenceNr = Math.Max(LastScannedSequenceNr, Math.Min(through, success.HighestSequenceNr));
                        Log.Debug("replay completed for persistenceId [{0}], scanned through [{1}]", PersistenceId,
                            LastScannedSequenceNr);
                        ReceiveRecoverySuccess(success.HighestSequenceNr);
                        return true;

                    case ReplayMessagesFailure failure:
                        Log.Debug("replay failed for persistenceId [{0}], due to [{1}]", PersistenceId,
                            failure.Cause.Message);
                        Buffer.DeliverBuffer(TotalDemand);
                        OnErrorThenStop(failure.Cause);
                        return true;

                    case Request _:
                        Buffer.DeliverBuffer(TotalDemand);
                        return true;

                    case EventsByPersistenceIdPublisher.Continue _:
                        // skip during replay
                        return true;

                    case Cancel _:
                        Context.Stop(Self);
                        return true;

                    default:
                        return false;
                }
            };
        }
    }

    internal sealed class LiveEventsByPersistenceIdPublisher : AbstractEventsByPersistenceIdPublisher
    {
        private readonly ICancelable _tickCancelable;

        public LiveEventsByPersistenceIdPublisher(string persistenceId, long fromSequenceNr, long toSequenceNr, int maxBufferSize, string writeJournalPluginId, TimeSpan refreshInterval)
            : base(persistenceId, fromSequenceNr, toSequenceNr, maxBufferSize, writeJournalPluginId)
        {
            _tickCancelable = Context.System.Scheduler.ScheduleTellRepeatedlyCancelable(refreshInterval, refreshInterval, Self, EventsByPersistenceIdPublisher.Continue.Instance, Self);
        }

        protected override void PostStop()
        {
            _tickCancelable.Cancel();
            base.PostStop();
        }

        protected override void ReceiveIdleRequest()
        {
            Buffer.DeliverBuffer(TotalDemand);
            if (Buffer.IsEmpty && IsRangeComplete)
                OnCompleteThenStop();
        }

        protected override void ReceiveRecoverySuccess(long highestSequenceNr)
        {
            Buffer.DeliverBuffer(TotalDemand);
            if (Buffer.IsEmpty && IsRangeComplete)
                OnCompleteThenStop();
            else if (IsTimeForReplay && LastScannedSequenceNr < highestSequenceNr)
                Self.Tell(EventsByPersistenceIdPublisher.Continue.Instance);

            Context.Become(Idle);
        }
    }

    internal sealed class CurrentEventsByPersistenceIdPublisher : AbstractEventsByPersistenceIdPublisher
    {
        public CurrentEventsByPersistenceIdPublisher(string persistenceId, long fromSequenceNr, long toSequenceNr, int maxBufferSize, string writeJournalPluginId)
            : base(persistenceId, fromSequenceNr, toSequenceNr, maxBufferSize, writeJournalPluginId)
        {
        }

        public void ReceiveInitialRequest()
        {
            Replay();
        }

        protected override void ReceiveIdleRequest()
        {
            Buffer.DeliverBuffer(TotalDemand);
            if (Buffer.IsEmpty && IsRangeComplete)
                OnCompleteThenStop();
            else
                Self.Tell(EventsByPersistenceIdPublisher.Continue.Instance);
        }

        protected override void ReceiveRecoverySuccess(long highestSequenceNr)
        {
            Buffer.DeliverBuffer(TotalDemand);
            if (highestSequenceNr < ToSequenceNr)
                ToSequenceNr = highestSequenceNr;
            if (Buffer.IsEmpty && IsRangeComplete)
                OnCompleteThenStop();
            else
                Self.Tell(EventsByPersistenceIdPublisher.Continue.Instance);

            Context.Become(Idle);
        }
    }
}
