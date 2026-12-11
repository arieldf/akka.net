// -----------------------------------------------------------------------
//  <copyright file="AkkaTelemetryHostingExtensions.cs" company="Akka.NET Project">
//      Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
//  </copyright>
// -----------------------------------------------------------------------

#nullable enable
using Akka.Hosting;
using OpenTelemetry.Metrics;

namespace Akka.Telemetry.Hosting;

/// <summary>
/// Configures actor event metrics for Akka.Hosting and OpenTelemetry.
/// </summary>
public static class AkkaTelemetryHostingExtensions
{
    /// <summary>
    /// Registers <see cref="ActorTelemetry"/> at actor system startup. Lifecycle events are
    /// enabled by default. Set <c>akka.actor.telemetry.enabled = off</c> in application
    /// configuration to collect only delivery issues.
    /// </summary>
    /// <param name="builder">The actor system configuration builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static AkkaConfigurationBuilder WithActorTelemetry(this AkkaConfigurationBuilder builder)
    {
        return builder.AddHocon(ActorTelemetry.DefaultConfig, HoconAddMode.Append)
            .WithExtension<ActorTelemetryExtensionProvider>();
    }

    /// <summary>
    /// Subscribes the application's OpenTelemetry provider to the <see cref="ActorTelemetry"/> meter.
    /// Enable event collection separately with <see cref="WithActorTelemetry"/>.
    /// </summary>
    /// <param name="builder">The application's meter provider builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static MeterProviderBuilder AddAkkaInstrumentation(this MeterProviderBuilder builder)
    {
        return builder.AddMeter(ActorTelemetry.MeterName);
    }
}
