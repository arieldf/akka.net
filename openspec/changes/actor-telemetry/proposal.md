# Open-source actor telemetry for Akka.NET

**Status** — Implementation started on the 1.6 development line. The [event metrics preview](../../../src/contrib/telemetry/Akka.Telemetry/README.md) and [queue experiment](queue-experiment.md) are available. The remaining capabilities are planned.

## Why

An `Ask` times out after 200 ms. Did the target spend that time waiting for a turn, running a slow handler, or waiting on a dependency? A useful dashboard should lead from the timeout rate to one trace and its logs. Developers should be able to get that answer without editing each actor.

For example, a trace could show a request that waited 240 ms in the mailbox and then ran for 8 ms. The caller had already timed out when the actor started. Optimizing the handler alone would miss the delay. An equally slow request with 8 ms of waiting and 240 ms of handling calls for a different investigation.

## What Changes

* Ship an opt-in `Akka.Telemetry` extension and a thin `Akka.Telemetry.Hosting` integration in this repository. Start with observed actor lifecycle events and delivery problems.
* Add timing and trace propagation at the actor runtime boundaries. Keep the implementation in the modules that know when work actually starts and ends. Applications choose their OpenTelemetry providers, sampling and exporters.
* Select trace detail by actor, path, message and sharded entity. Preserve causality through hidden infrastructure and place hard bounds on spans and event volume.
* Offer expiring diagnostic sessions and a bounded, optional flight recorder for investigations with or without a sampled trace.
* Extend the same conventions across remoting, cluster sharding, recovery, journals, snapshots and existing stream and log integration.
* Publish the signal definitions, a runnable timeout reproduction, a dashboard and a troubleshooting guide alongside the packages. Test the example as part of the release.

[Phobos's automatic actor instrumentation](https://phobos.petabridge.com/articles/captured-data.html) is the reference experience. The proposed OSS release centers on diagnosing slow requests with bounded telemetry costs. The extension, schema, example and operational assets would all ship under the [repository license](../../../LICENSE).

## Capabilities

### New Capabilities

* [actor-telemetry](specs/actor-telemetry/spec.md) defines the behavior of the local release, including opt-in, isolation, delivery timing and timeout semantics.
* [actor-tracing](specs/actor-tracing/spec.md) defines detail levels, selectors, propagation and sampling.
* [actor-diagnostic-sessions](specs/actor-diagnostic-sessions/spec.md) defines scoped runtime changes and their limits.
* [actor-flight-recorder](specs/actor-flight-recorder/spec.md) defines bounded diagnostic history and safe snapshots.
* [actor-telemetry-integrations](specs/actor-telemetry-integrations/spec.md) defines cross-module trace continuity, operational metrics and compatibility.

### Modified Capabilities

None proposed. Existing lifecycle event consumers, stream tracing and log correlation remain supported.

## Impact

The first preview needs no runtime changes. Local request tracing requires changes in `Akka` and a benchmark decision on how to carry context through a mailbox. The local release leaves the wire format and persisted data unchanged. Remote propagation, cluster diagnostics and persistence each get a separate compatibility review.

See the [project structure and technical decisions](design.md), [tracing and incident workflow](tracing.md), [integration design](integrations.md) and [phased implementation plan](tasks.md).
