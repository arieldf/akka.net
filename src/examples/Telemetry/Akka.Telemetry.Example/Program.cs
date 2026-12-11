#nullable enable

using System;
using System.Diagnostics.Metrics;
using System.Linq;
using Akka.Actor;
using Akka.Actor.Setup;
using Akka.Configuration;
using Akka.Telemetry;

using var listener = new MeterListener();
listener.InstrumentPublished = (instrument, meterListener) =>
{
    if (instrument.Meter.Name == ActorTelemetry.MeterName)
        meterListener.EnableMeasurementEvents(instrument);
};
listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
{
    if (value == 0)
        return;
    var labels = tags.ToArray().Select(tag => $"{tag.Key}={tag.Value}");
    Console.WriteLine($"{instrument.Name} {string.Join(" ", labels)} {value}");
});
listener.Start();

var config = ConfigurationFactory.ParseString($$"""
    akka.loglevel = WARNING
    akka.telemetry.actor-groups {
        "{{typeof(Worker).FullName}}" = workers
    }
    """).WithFallback(ActorTelemetry.DefaultConfig);
var setup = BootstrapSetup.Create().WithConfig(config)
    .And(ExtensionsSetup.Create(new ActorTelemetryExtensionProvider()));
var system = ActorSystem.Create("example", setup);
try
{
    for (var i = 0; i < 2; i++)
    {
        var worker = system.ActorOf(Props.Create<Worker>(), $"worker-{i}");
        worker.Tell(42); // Workers only accept strings.
        if (!await worker.GracefulStop(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("Worker did not stop in time.");
    }

    listener.RecordObservableInstruments();
}
finally
{
    await system.Terminate();
}

sealed class Worker : ReceiveActor
{
    public Worker()
    {
        Receive<string>(text => Console.WriteLine(text));
    }
}
