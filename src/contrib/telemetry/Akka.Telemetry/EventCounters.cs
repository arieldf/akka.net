//-----------------------------------------------------------------------
// <copyright file="EventCounters.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Threading;
using Akka.Actor;
using Akka.Configuration;
using Akka.Event;

namespace Akka.Telemetry;

// EventStream invokes Tell on the publisher's thread. Only update fixed counters here.
// A subscriber mailbox could retain arbitrary payloads and emit its own dead letters on overflow.
internal sealed class EventCounters : MinimalActorRef
{
    private sealed class Lifecycle
    {
        public long Started;
        public long Stopped;
        public long Restarted;
    }

    private const string GroupsPath = "akka.telemetry.actor-groups";
    private readonly Dictionary<string, Lifecycle> _byType = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Lifecycle> _groups = new(StringComparer.Ordinal);
    private readonly Lifecycle _other = new();
    private readonly KeyValuePair<string, object?> _system;
    private long _deadLetters;
    private long _suppressed;
    private long _dropped;
    private long _unhandled;

    public override IActorRefProvider Provider { get; }
    public override ActorPath Path { get; }

    public EventCounters(ExtendedActorSystem system)
    {
        Provider = system.Provider;
        Path = Provider.TempPath();
        _system = new("akka.actor.system", system.Name);
        _groups.Add("other", _other);

        var config = system.Settings.Config.GetConfig(GroupsPath);
        if (config is null)
            return;
        if (!config.Root.IsObject())
            throw new ConfigurationException($"{GroupsPath} must map actor type names to group names.");

        foreach (var (typeName, value) in config.AsEnumerable())
        {
            var name = value.GetString();
            if (string.IsNullOrWhiteSpace(name))
                throw new ConfigurationException($"Expected a group name for [{typeName}] in {GroupsPath}.");
            if (!_groups.TryGetValue(name, out var group))
            {
                group = new Lifecycle();
                _groups.Add(name, group);
            }
            _byType.Add(typeName, group);
        }
    }

    protected override void TellInternal(object message, IActorRef sender)
    {
        switch (message)
        {
            case ActorStarted started:
                Interlocked.Increment(ref GroupFor(started).Started);
                break;
            case ActorStopped stopped:
                Interlocked.Increment(ref GroupFor(stopped).Stopped);
                break;
            case ActorRestarted restarted:
                Interlocked.Increment(ref GroupFor(restarted).Restarted);
                break;
            case DeadLetter:
                Interlocked.Increment(ref _deadLetters);
                break;
            case SuppressedDeadLetter:
                Interlocked.Increment(ref _suppressed);
                break;
            case Dropped:
                Interlocked.Increment(ref _dropped);
                break;
            case UnhandledMessage:
                Interlocked.Increment(ref _unhandled);
                break;
        }
    }

    private Lifecycle GroupFor(IActorTelemetryEvent evt)
    {
        if (_byType.Count == 0)
            return _other;
        var name = string.IsNullOrEmpty(evt.ActorTypeOverride) ? evt.ActorType?.FullName : evt.ActorTypeOverride;
        return name != null && _byType.TryGetValue(name, out var group) ? group : _other;
    }

    public IEnumerable<Measurement<long>> ObserveLifecycle()
    {
        foreach (var (name, group) in _groups)
        {
            var label = new KeyValuePair<string, object?>("akka.actor.group", name);
            yield return new(Volatile.Read(ref group.Started), _system, label, new("akka.actor.event", "started"));
            yield return new(Volatile.Read(ref group.Stopped), _system, label, new("akka.actor.event", "stopped"));
            yield return new(Volatile.Read(ref group.Restarted), _system, label, new("akka.actor.event", "restarted"));
        }
    }

    public IEnumerable<Measurement<long>> ObserveIssues()
    {
        yield return new(Volatile.Read(ref _deadLetters), _system, new("akka.actor.event", "dead-letter"));
        yield return new(Volatile.Read(ref _suppressed), _system, new("akka.actor.event", "suppressed"));
        yield return new(Volatile.Read(ref _dropped), _system, new("akka.actor.event", "dropped"));
        yield return new(Volatile.Read(ref _unhandled), _system, new("akka.actor.event", "unhandled"));
    }
}
