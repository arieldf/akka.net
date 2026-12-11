# Akka.Telemetry

Collect actor lifecycle and delivery events with the .NET `Akka.Telemetry` meter. This preview supports event metrics. Message tracing and mailbox timing are planned separately.

## Akka.Hosting

Reference `Akka.Telemetry.Hosting` and `OpenTelemetry.Extensions.Hosting`. Configure your exporter on the application's existing provider.

```csharp
using Akka.Hosting;
using Akka.Telemetry.Hosting;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;

builder.Services.AddAkka("orders", akka => akka.WithActorTelemetry());
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics.AddAkkaInstrumentation());
```

The registration supplies `akka.actor.telemetry.enabled = on` as a fallback. To collect only delivery issues, set the flag to `off` in the higher-priority application configuration.

## Plain actor system

Reference `Akka.Telemetry`. Subscribe with `AddMeter(ActorTelemetry.MeterName)` on a meter provider or use a .NET `MeterListener`.

```csharp
using Akka.Actor;
using Akka.Actor.Setup;
using Akka.Configuration;
using Akka.Telemetry;

var config = ConfigurationFactory.ParseString("""
    akka.telemetry.actor-groups {
        "Orders.InventoryActor" = inventory
    }
    """).WithFallback(ActorTelemetry.DefaultConfig);
var setup = BootstrapSetup.Create().WithConfig(config)
    .And(ExtensionsSetup.Create(new ActorTelemetryExtensionProvider()));
var system = ActorSystem.Create("orders", setup);
```

For an existing system, `ActorTelemetry.Get(system)` starts observation once. It respects the lifecycle setting read at startup. Repeated calls return the same extension.

## Metric reference

Both instruments are cumulative observable counters in `{event}` units. Each includes `akka.actor.system` (the system name) and `akka.actor.event`. Use distinct, stable system names when several systems report to one provider.

| Instrument | Event values | Additional labels |
| --- | --- | --- |
| `akka.actor.lifecycle` | `started`, `stopped`, `restarted` | `akka.actor.group` |
| `akka.actor.delivery.issues` | `dead-letter`, `suppressed`, `dropped`, `unhandled` | None |

The group map matches a lifecycle event's type override when present, otherwise the full CLR type name. Use quoted, case-sensitive keys in raw HOCON to preserve dotted names in Hosting. Multiple keys can share a group. Unmapped values, including system actors, use `other`. Only the configured group labels are exported. Payloads, actor paths and exception messages are excluded.

Counts start at subscription. Early startup events may be missing, so subtracting stops from starts cannot reliably give a live actor count. A restart has its own counter. Some suppressed dead letters are expected system traffic.

The event subscriber updates fixed atomic totals without queuing events. Collectors read them on demand. Collect before system termination if the last interval matters, as the extension disposes its meter on termination.

Run the [listener example](https://github.com/akkadotnet/akka.net/tree/dev/src/examples/Telemetry/Akka.Telemetry.Example) or see the [Grafana dashboard and Prometheus instructions](https://github.com/akkadotnet/akka.net/tree/dev/src/examples/Telemetry/dashboards).
