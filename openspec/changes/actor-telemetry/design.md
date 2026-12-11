# Akka.Telemetry design

The first checkpoint supports [event metrics](../../../src/contrib/telemetry/Akka.Telemetry/README.md) with a [listener example](../../../src/examples/Telemetry/Akka.Telemetry.Example/README.md) and [dashboard](../../../src/examples/Telemetry/dashboards/README.md). The runtime timing, tracing and incident features below describe later checkpoints.

## The operator experience

Start with a dashboard showing request outcomes, mailbox wait and handler duration side by side. Select a slow observation to open the corresponding sampled trace, then follow its correlated logs. The sample application should reproduce both cases in the [proposal](proposal.md) from a sampled HTTP request without changing the actor code between runs.

An illustrative trace for one late delivery would look like this.

```text
Time from send       0 ms                 200 ms     240 ms    248 ms
Caller               |----- Ask timeout -----|
Target mailbox       |----------- waiting --------------|
Target actor                                            |-- run --|
```

The wait is a measurement attached to the receive span. The caller's span ends at the timeout. The later receive keeps the original trace ID. This tells the operator when the delay occurred. Dispatcher saturation, suspension and a busy target are all possible causes of a long wait. Compare percentiles across groups to spot a pattern. Use one trace to reconstruct an individual request, since adding two p99s cannot give its duration.

## Project structure

Keep this in `Akka.slnx`. Ship two optional NuGet packages. Keep the runtime probes in the existing assemblies so that changes in dispatch or scheduling and their instrumentation can be tested together.

```text
src/
  core/
    Akka/Diagnostics/                 Actor instruments and delivery context
    Akka.Tests/Diagnostics/           Runtime behavior and propagation tests
  contrib/
    telemetry/
      Akka.Telemetry/                 ActorSystem extension and event metrics
      Akka.Telemetry.Tests/
    hosting/
      Akka.Telemetry.Hosting/         Akka.Hosting and OpenTelemetry builders
      Akka.Telemetry.Hosting.Tests/
  benchmark/Akka.Benchmarks/Actor/    Cost per message, actor and Ask
  examples/Telemetry/                 Timeout demo, collector and dashboard
docs/articles/telemetry/              Setup, signal reference and troubleshooting
```

| Owner | Dependencies and responsibilities |
| --- | --- |
| `Akka` | Use `System.Diagnostics.ActivitySource` and `System.Diagnostics.Metrics.Meter`, both named `Akka.Actor`. Read per-system settings at startup. Keep delivery state internal. |
| `Akka.Telemetry` | Reference `Akka` only. Own one subscription per system per event family, a per-system `Akka.Telemetry` meter, settings defaults and cleanup. Provide programmatic registration for plain actor systems. |
| `Akka.Telemetry.Hosting` | Reference `Akka.Telemetry` and `Akka.Hosting`. Map typed options to the same settings, register the extension and expose helpers to subscribe to the meters and sources. |
| Application | Choose the SDK, resource identity, sampler, views, collector and exporters. Own flushing and shutdown of providers. |

An event-only library could ship independently, but it cannot see ordinary deliveries. A custom actor base class would miss existing actors. Replacing actor providers would tie each release to provider internals. The in-repo design keeps the extension usable without Hosting and leaves the OpenTelemetry SDK out of the core dependency graph.

## Configuration

Proposed hosted API for the local release, with exporter and resource configuration omitted.

```csharp
builder.Services.AddAkka("orders", akka => akka.WithActorTelemetry(options =>
{
    options.Tracing = true;
    options.MailboxTiming = true;
}));
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics.AddAkkaInstrumentation())
    .WithTracing(traces => traces.AddAkkaInstrumentation());
builder.Logging.AddOpenTelemetry(logs => logs.AddAkkaTraceCorrelation());
```

`WithActorTelemetry()` enables event metrics and local handler metrics. The demo opts into tracing and mailbox timing separately because they need delivery metadata. Registering a listener alone never opts another actor system into instrumentation.

Use [typed extension registration](../../../src/contrib/hosting/Akka.Hosting/AkkaConfigurationBuilder.cs#L330) in Hosting and [ExtensionsSetup](../../../src/core/Akka/Actor/Setup/ExtensionsSetup.cs) for a plain actor system. When lifecycle metrics are requested, supply the [existing lifecycle switch](../../../src/core/Akka/Configuration/akka.conf#L131) before system creation, below user configuration and above framework defaults. Honor an explicit `akka.actor.telemetry.enabled = off`. Give the new delivery switches their own keys under `akka.actor.diagnostics`. Enabling the old switch alone retains today's behavior.

The metrics helper registers both meters. The trace helper registers `Akka.Actor`. Offer an explicit option to include the existing [Akka.Streams source](../../../src/core/Akka.Streams/Implementation/StreamsDiagnostics.cs#L36). Reuse [log correlation](../../../docs/articles/hosting/opentelemetry.md) and the user's logging configuration.

## Signals and cost controls

| Proposed instrument | Type | Meaning |
| --- | --- | --- |
| `akka.actor.lifecycle` | Counter | Observed starts, stops and restarts by event kind and actor group |
| `akka.actor.delivery.issues` | Counter | Observed dead letters, suppressed dead letters, drops and unhandled messages by kind |
| `akka.actor.processing.duration` | Histogram in seconds | One observation per completed user handler, including awaited time, by actor group and outcome |
| `akka.actor.mailbox.wait` | Histogram in seconds | Local enqueue to start of processing by actor group, for supported deliveries |
| `akka.actor.ask.duration` | Histogram in seconds | Caller wait by outcome, including timeout and cancellation |

Use the processing histogram count for throughput. Record each enabled metric independently of trace sampling. Group by a bounded system label and a configured actor type alias, with an `other` bucket for unmapped types. Use finite outcome sets. Never attach actor paths, entity or persistence IDs, trace IDs or message contents as metric labels. Avoid payload formatting, exception text and arbitrary baggage in traces. Allow approved message type names on recorded spans only.

Record timings while the relevant activity is current. With SDK and backend support, [OpenTelemetry exemplars](https://opentelemetry.io/docs/languages/dotnet/metrics/exemplars/) can connect an individual observation to its sampled trace. Apply the allowlist before recording because discarded attributes can still appear on exemplars. The dashboard must remain useful without exemplar support.

## Investigating unsampled requests

After the local release, add a time-limited diagnostic mode for a single actor group. For example, an operator could ask the application to retain the next 128 deliveries with more than 100 ms of mailbox wait over the next 60 seconds. Show wait, handling time, outcome and any sampled trace reference. This helps investigate intermittent delays without enabling full tracing across the system.

Use the timings already enabled for that group. Require a local application call, cap records and memory per system, and expire the data automatically. Keep payloads and actor references out of the buffer. A request that was never sampled can provide timing evidence only. Test expiry, concurrent captures, overload and memory retention before shipping this option.

## Where to instrument

### Lifecycle and delivery problems

Subscribe to [IActorTelemetryEvent](../../../src/core/Akka/Actor/ActorTelemetry.cs) and [AllDeadLetters](../../../src/core/Akka/Event/DeadLetter.cs) once. Classify each event once, including [UnhandledMessage](../../../src/core/Akka/Event/UnhandledMessage.cs). Exclude the subscriber's own traffic. Detach subscriptions on termination. [System startup](../../../src/core/Akka/Actor/Internal/ActorSystemImpl.cs#L219) initializes the provider before loading extensions, so observed starts minus stops cannot establish a reliable live count.

The [standard bounded queue](../../../src/core/Akka/Dispatch/MessageQueues/BoundedMessageQueue.cs#L64) sends overflow to dead letters. That can feed new events back into this subscriber. The preview instead uses a [local counter reference](../../../src/contrib/telemetry/Akka.Telemetry/EventCounters.cs) with no mailbox. Publishers perform a fixed classification, optional lookup in a read-only group map and an atomic increment. Meter listeners read cumulative totals at collection time. No event backlog, payload retention or exporter call is needed on the publishing thread.

For each system with G unique group labels including `other`, the maximum number of event series is 4 + 3G with lifecycle enabled and 4 with it disabled. Use unique, stable system names within a provider. The default group is `other`. An event's explicit type override takes precedence over its full CLR type name. Unmatched values never create groups. An already running system can start observing future events but cannot change the startup lifecycle switch.

### Local delivery

1. Capture the sender's `ActivityContext` and a monotonic enqueue timestamp independently, only when required. Associate both with a single delivery. The same message instance can be sent concurrently under different parents.
2. Prototype an opt-in queue entry containing the original [Envelope](../../../src/core/Akka/Actor/Message.cs), timestamp and context in the [default FIFO queue](../../../src/core/Akka/Dispatch/MessageQueues/UnboundedMessageQueue.cs). Keep the existing storage when disabled. Compare the extra queue memory against a compact entry with an optional reference to context. Carry metadata and envelope together through [dequeue](../../../src/core/Akka/Dispatch/Mailbox.cs#L411). Avoid extra fields on every public envelope, parallel queues and payload wrappers.
3. At [actor invocation](../../../src/core/Akka/Actor/ActorCell.DefaultMessages.cs#L58), start one `akka.actor.process` consumer span for a traced user message. Parent it to the captured single-message context, consistent with [OpenTelemetry messaging guidance](https://opentelemetry.io/docs/specs/semconv/messaging/messaging-spans/). Default to continuing existing traces. Leave background ticks without a parent untraced. Exclude system messages and the telemetry infrastructure.
4. Restore the dispatcher's previous activity on every exit. For `ReceiveAsync`, transfer responsibility for ending the operation to [ActorTaskScheduler](../../../src/core/Akka/Dispatch/ActorTaskScheduler.cs#L171). Cover inline completion, suspension, fault and cancellation exactly once. Record outcome before supervision, preserving the original exception. Telemetry listener failures must leave delivery and supervision intact.

The first prototype covers the standard local FIFO path. A queue that cannot carry metadata keeps its configured semantics and handler metrics. Omit unavailable wait samples and parentage and report the limitation once at startup or queue creation. Test pre-start buffering, serialization verification, priority ordering and [stash reconstruction](../../../src/core/Akka/Actor/Stash/Internal/AbstractStash.cs#L87) explicitly. On supported unstash paths preserve the originating trace and start a fresh wait at re-enqueue. Document the coverage matrix before release.

### Request and reply

Start `akka.actor.ask` at [Ask creation](../../../src/core/Akka/Actor/Futures.cs#L147) before cancellation or timers can win. Use its context for delivery, then restore the caller's ambient context immediately. Close it once on the winning [future completion](../../../src/core/Akka/Actor/ActorRef.cs#L141) or a synchronous factory or send failure. Derive the outcome from the winning completion because a late reply can also call `CleanupAsk`. Restore the responder or timer thread's activity after recording. Preserve the existing late-reply, cancellation and cleanup behavior.

### Distributed follow-up

Prototype a bounded, versioned W3C trace context in [Artery's optional metadata section](../../../src/core/Akka.Remote/Artery/ArteryEnvelopeCodec.cs#L369). The current reader skips the section. Prove compatibility with older peers before enabling writes. Never subtract monotonic clocks from different nodes. Leave classic remoting, serialized messages and persisted events unchanged. Document a trace boundary wherever propagation is unavailable.

Add sharding, cluster and persistence instruments in their owning assemblies when each has an operator use case and measured cost. Start with region-level imbalance and recovery duration. Keep routing detail optional, and keep entity identifiers out of metric labels.

## Release and rollback

Version the meter names, operation names, units, instrument types, label keys and outcome vocabulary with their packages. Before stabilizing a signal, capture its exported form in a contract test and link a consuming query. Additive dimensions still need a cardinality review. For incompatible changes publish a migration and a bounded overlap period where appropriate.

Keep trace profiles, session admission, recorder storage and transport propagation separately disabled by default. Stop an investigation by closing its handle. Restore startup defaults on the next deployment to remove delivery instrumentation. Remove both the extension registration and its lifecycle fallback to roll back event metrics. Existing applications that use the legacy switch independently retain it. A mixed-version cluster must keep working with metadata writes disabled throughout rollback.
