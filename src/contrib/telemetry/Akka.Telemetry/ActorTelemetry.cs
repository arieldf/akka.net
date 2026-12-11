//-----------------------------------------------------------------------
// <copyright file="ActorTelemetry.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System.Diagnostics.Metrics;
using Akka.Actor;
using Akka.Configuration;
using Akka.Event;

namespace Akka.Telemetry;

/// <summary>
/// Exposes observed lifecycle and delivery events as cumulative .NET metrics for one actor system.
/// </summary>
public sealed class ActorTelemetry : IExtension
{
    /// <summary>The meter to subscribe to when collecting actor event metrics.</summary>
    public const string MeterName = "Akka.Telemetry";

    /// <summary>
    /// Supply as a configuration fallback before system creation to enable lifecycle events.
    /// Registering the extension on an existing system leaves its settings unchanged.
    /// </summary>
    public static Config DefaultConfig { get; } = ConfigurationFactory.ParseString("akka.actor.telemetry.enabled = on");

    /// <summary>Starts the event subscription once and returns the system's telemetry extension.</summary>
    public static ActorTelemetry Get(ActorSystem system)
        => system.WithExtension<ActorTelemetry, ActorTelemetryExtensionProvider>();

    internal ActorTelemetry(ExtendedActorSystem system)
    {
        var subscriber = new EventCounters(system);
        var meter = new Meter(MeterName);
        try
        {
            meter.CreateObservableCounter<long>("akka.actor.delivery.issues", subscriber.ObserveIssues,
                "{event}", "Delivery issues observed on the local event stream.");
            system.EventStream.Subscribe(subscriber, typeof(AllDeadLetters));

            if (system.Settings.EmitActorTelemetry)
            {
                meter.CreateObservableCounter<long>("akka.actor.lifecycle", subscriber.ObserveLifecycle,
                    "{event}", "Actor lifecycle events observed since subscription.");
                system.EventStream.Subscribe(subscriber, typeof(IActorTelemetryEvent));
            }

            system.RegisterOnTermination(Stop);
        }
        catch
        {
            Stop();
            throw;
        }

        void Stop()
        {
            try
            {
                system.EventStream.Unsubscribe(subscriber);
            }
            finally
            {
                meter.Dispose();
            }
        }
    }
}

/// <summary>Registers <see cref="ActorTelemetry"/> at actor system startup.</summary>
public sealed class ActorTelemetryExtensionProvider : ExtensionIdProvider<ActorTelemetry>
{
    /// <inheritdoc />
    public override ActorTelemetry CreateExtension(ExtendedActorSystem system) => new(system);
}
