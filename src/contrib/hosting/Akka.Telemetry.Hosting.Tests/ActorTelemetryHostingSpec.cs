// -----------------------------------------------------------------------
//  <copyright file="ActorTelemetryHostingSpec.cs" company="Akka.NET Project">
//      Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
//  </copyright>
// -----------------------------------------------------------------------

#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Actor.Setup;
using Akka.Hosting;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using Xunit;
using HostingTestKit = Akka.Hosting.TestKit.TestKit;

namespace Akka.Telemetry.Hosting.Tests;

public sealed class ActorTelemetryHostingSpec(ITestOutputHelper output)
    : HostingTestKit(nameof(ActorTelemetryHostingSpec), output)
{
    protected override void ConfigureAkka(AkkaConfigurationBuilder builder, IServiceProvider provider)
    {
        builder.WithActorTelemetry().WithActorTelemetry();
    }

    [Fact(DisplayName = "Repeated registration should start one extension")]
    public void Should_RegisterOneProvider_When_RegisteredTwice()
    {
        Assert.True(Sys.Settings.EmitActorTelemetry);
        Assert.True(Sys.TryGetExtension<ActorTelemetry>(out _));
        Assert.Single(Sys.Settings.Setup.Get<ExtensionsSetup>().Value.ExtensionIds
            .OfType<ActorTelemetryExtensionProvider>());
    }

    [Fact(DisplayName = "One OpenTelemetry provider should export each actor system's restarts separately")]
    public async Task Should_ExportDistinctRestarts_When_SystemsShareOneProvider()
    {
        var exporter = new RestartExporter();
        var reader = new BaseExportingMetricReader(exporter);
        using var provider = Sdk.CreateMeterProviderBuilder()
            .AddAkkaInstrumentation()
            .AddReader(reader)
            .Build();

        var second = ActorSystem.Create("second", ActorTelemetry.DefaultConfig);
        try
        {
            ActorTelemetry.Get(second);
            Sys.EventStream.Publish(new ActorRestarted(TestActor, GetType(), new InvalidOperationException()));
            var restart = new ActorRestarted(second.DeadLetters, GetType(), new InvalidOperationException());
            second.EventStream.Publish(restart);
            second.EventStream.Publish(restart);
            Assert.True(reader.Collect(5000));
            Assert.Equal(1, exporter.Restarts[Sys.Name]);
            Assert.Equal(2, exporter.Restarts[second.Name]);
        }
        finally
        {
            await second.Terminate().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
    }

    private sealed class RestartExporter : BaseExporter<Metric>
    {
        public Dictionary<string, long> Restarts { get; } = new();

        public override ExportResult Export(in Batch<Metric> metrics)
        {
            Restarts.Clear();
            foreach (var metric in metrics)
            {
                if (metric.Name != "akka.actor.lifecycle")
                    continue;

                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    string? system = null;
                    var restarted = false;
                    foreach (var tag in point.Tags)
                    {
                        if (tag is { Key: "akka.actor.system", Value: string name })
                            system = name;
                        if (tag is { Key: "akka.actor.event", Value: "restarted" })
                            restarted = true;
                    }
                    if (restarted && system is not null)
                        Restarts[system] = Restarts.GetValueOrDefault(system) + point.GetSumLong();
                }
            }

            return ExportResult.Success;
        }
    }
}

public sealed class LifecycleOptOutSpec(ITestOutputHelper output)
    : HostingTestKit(nameof(LifecycleOptOutSpec), output)
{
    protected override void ConfigureAkka(AkkaConfigurationBuilder builder, IServiceProvider provider)
    {
        builder.AddHocon("akka.actor.telemetry.enabled = off", HoconAddMode.Prepend)
            .WithActorTelemetry();
    }

    [Fact(DisplayName = "An explicit lifecycle opt-out should still register the delivery metrics extension")]
    public void Should_RespectLifecycleOptOut_When_ExplicitlyDisabled()
    {
        Assert.False(Sys.Settings.EmitActorTelemetry);
        Assert.True(Sys.TryGetExtension<ActorTelemetry>(out _));
    }
}
