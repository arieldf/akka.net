//-----------------------------------------------------------------------
// <copyright file="ActorTelemetrySpec.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Actor.Setup;
using Akka.Configuration;
using Akka.Event;
using Xunit;

namespace Akka.Telemetry.Tests;

public sealed class ActorTelemetrySpec : TestKit.Xunit.TestKit
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly Config Settings = ConfigurationFactory.ParseString($$"""
        akka.log-dead-letters = off
        akka.telemetry.actor-groups {
          "{{typeof(Worker).FullName}}" = workers
          "WorkerAlias" = workers
        }
        """).WithFallback(ActorTelemetry.DefaultConfig);

    public ActorTelemetrySpec(ITestOutputHelper output) : base(Settings, nameof(ActorTelemetrySpec), output) { }

    private sealed class Worker : ReceiveActor
    {
        public Worker()
        {
            Receive<string>(text => Sender.Tell(text));
        }
    }

    [Fact(DisplayName = "Should_CountRealLifecycleEventsOnce_When_RegistrationIsRepeated")]
    public async Task Should_CountRealLifecycleEventsOnce_When_RegistrationIsRepeated()
    {
        using var metrics = new Measurements();
        Assert.Empty(metrics.Read(Sys.Name));
        Assert.Same(ActorTelemetry.Get(Sys), ActorTelemetry.Get(Sys));
        var actor = Sys.ActorOf(Props.Create<Worker>());
        await WatchAsync(actor);
        actor.Tell("ready");
        await ExpectMsgAsync("ready", Timeout);
        Sys.Stop(actor);
        await ExpectTerminatedAsync(actor, Timeout);

        var values = metrics.Read(Sys.Name);
        Assert.Equal(1, values[("workers", "started")]);
        Assert.Equal(1, values[("workers", "stopped")]);
        Assert.Equal(0, values[("workers", "restarted")]);
    }

    [Fact(DisplayName = "Should_ClassifyEachDeliveryIssueOnce_When_ThePayloadIsSensitive")]
    public void Should_ClassifyEachDeliveryIssueOnce_When_ThePayloadIsSensitive()
    {
        ActorTelemetry.Get(Sys);
        const string payload = "sensitive payload";
        Sys.EventStream.Publish(new DeadLetter(payload, TestActor, TestActor));
        Sys.EventStream.Publish(new SuppressedDeadLetter(payload, TestActor, TestActor));
        Sys.EventStream.Publish(new Dropped(payload, "sensitive reason", TestActor));
        Sys.EventStream.Publish(new UnhandledMessage(payload, TestActor, TestActor));

        using var metrics = new Measurements();
        var values = metrics.Read(Sys.Name);
        foreach (var kind in new[] { "dead-letter", "suppressed", "dropped", "unhandled" })
            Assert.Equal(1, values[(null, kind)]);
        Assert.Equal(4, values.Keys.Count(key => key.Group is null));
    }

    [Fact(DisplayName = "Should_KeepOnlyConfiguredGroups_When_ManyPublishersUseUniqueAliases")]
    public void Should_KeepOnlyConfiguredGroups_When_ManyPublishersUseUniqueAliases()
    {
        ActorTelemetry.Get(Sys);
        var subject = TestActor;
        var cause = new Exception("sensitive reason");
        Parallel.For(0, 10000, i => Sys.EventStream.Publish(new ActorRestarted(subject, typeof(Worker),
            cause, i % 2 == 0 ? "WorkerAlias" : $"private-{i}")));

        using var metrics = new Measurements();
        var values = metrics.Read(Sys.Name);
        Assert.Equal(5000, values[("workers", "restarted")]);
        Assert.Equal(5000, values[("other", "restarted")]);
        Assert.Equal(6, values.Keys.Count(key => key.Group is not null));
    }

    [Fact(DisplayName = "Should_RemoveOnlyTheStoppedSystem_When_SystemsShareAListener")]
    public async Task Should_RemoveOnlyTheStoppedSystem_When_SystemsShareAListener()
    {
        using var metrics = new Measurements();
        ActorTelemetry.Get(Sys);
        var setup = BootstrapSetup.Create().WithConfig("akka.actor.telemetry.enabled = off")
            .And(ExtensionsSetup.Create(new ActorTelemetryExtensionProvider()));
        var second = ActorSystem.Create("deliveryOnly", setup);
        try
        {
            second.EventStream.Publish(new ActorStarted(TestActor, typeof(Worker)));
            second.EventStream.Publish(new UnhandledMessage("data", TestActor, TestActor));
            var values = metrics.Read(second.Name);
            Assert.Equal(4, values.Count);
            Assert.Equal(1, values[(null, "unhandled")]);
            Assert.Equal(0, metrics.Read(Sys.Name)[(null, "unhandled")]);
        }
        finally
        {
            await second.Terminate().WaitAsync(Timeout, TestContext.Current.CancellationToken);
        }
        Assert.Empty(metrics.Read(second.Name));
        Assert.NotEmpty(metrics.Read(Sys.Name));
    }

    private sealed class Measurements : IDisposable
    {
        private readonly MeterListener _listener = new();
        private readonly Dictionary<(string? Group, string Kind), long> _values = new();
        private string? _system;

        public Measurements()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == ActorTelemetry.MeterName)
                    listener.EnableMeasurementEvents(instrument);
            };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                var attributes = tags.ToArray().ToDictionary(pair => pair.Key, pair => (string)pair.Value!);
                if (attributes["akka.actor.system"] != _system)
                    return;
                var group = attributes.GetValueOrDefault("akka.actor.group");
                Assert.Equal(group == null ? "akka.actor.delivery.issues" : "akka.actor.lifecycle", instrument.Name);
                Assert.Equal(group == null ? 2 : 3, tags.Length);
                _values.Add((group, attributes["akka.actor.event"]), value);
            });
            _listener.Start();
        }

        public Dictionary<(string? Group, string Kind), long> Read(string system)
        {
            _system = system;
            _values.Clear();
            _listener.RecordObservableInstruments();
            return _values;
        }

        public void Dispose() => _listener.Dispose();
    }
}
