# Phased implementation plan

Use this checklist to distinguish released behavior from design work. Checked items have local evidence. The first checkpoint covers the event preview and the isolated queue experiment. Package publication is a separate release action.

## 0. Prove the delivery model

- [x] 0.1 Compare the existing envelope, inline parent and optional parent reference using one shared payload and 0%, 1% and 100% context presence. Record [pilot results and limitations](queue-experiment.md).
- [ ] 0.2 Record a Release baseline with the [actor benchmarks](../../../src/benchmark/Akka.Benchmarks/Actor). Include one-way sends, ping-pong, fan-in, synchronous and suspended receives, actor churn and Ask.
- [ ] 0.3 Prototype delivery through a real mailbox with concurrent senders, one singleton payload and a suspended handler. Prove delivery identity, trace parentage and safe cleanup under shutdown and rejection.
- [ ] 0.4 Run repeated paired comparisons on the same machine with instrumentation disabled, enabled without listeners, handler metrics, queue timing, sampled tracing and full tracing. Publish throughput, p99 latency, allocations per message and retained memory under backlog. Measure exporter costs separately.

**Decision** — Target zero extra allocations per message when disabled and investigate repeatable throughput losses above 2%. Choose the representation from real workloads before adopting it in the runtime. Retain the existing default queue until this decision.

## 1. Collect actor events

- [x] 1.1 Register the two packages and their tests in Akka.slnx. Support [plain and hosted startup](../../../src/contrib/telemetry/Akka.Telemetry/README.md), typed extension registration and explicit lifecycle opt-out.
- [x] 1.2 Collect lifecycle and delivery counters with fixed storage. Exercise actual starts and stops, duplicate registration, concurrent publication, 10,000 events with thousands of distinct overrides, two systems, termination and collection via the OpenTelemetry SDK.
- [x] 1.3 Run the [listener example](../../../src/examples/Telemetry/Akka.Telemetry.Example/README.md), check API snapshots, pack both projects and provide a [Grafana dashboard](../../../src/examples/Telemetry/dashboards/README.md).
- [ ] 1.4 Import the dashboard against a live collector and Prometheus instance. Check rates during actor churn, verify exported dimensions and compare resource use with and without a slow collector. Exercise programmatic startup in a Native AOT consumer.

**Release check** — Existing actor implementations remain unchanged. A delayed collector cannot create a dead-letter loop. Verify the installation guide starting with an empty application.

## 2. Trace local messages

- [ ] 2.1 Add the selected internal representation and independent per-system switches for processing, queue timing and tracing. Cover the [delivery matrix](integrations.md) and publish feature coverage by mailbox and dispatcher.
- [ ] 2.2 Implement process spans and duration histograms. Test inline completion, suspension, faults, cancellation, supervision, termination, throwing listeners and thread context restoration using async TestKit, ActivityListener and MeterListener.
- [ ] 2.3 Verify pre-start buffering, serializer verification, self-send, stash, redelivery and custom queues. Compare message identity, sender, order, failures and dead letters to uninstrumented controls.
- [ ] 2.4 Implement Essential and parent continuation, including non-recording parents. Correlate an actor log, async stream stage and subsequent actor delivery without duplicating stage spans or leaking unrelated context.

**Release check** — Publish the measured cost and a real trace with known parents. Re-run the existing Streams, logging, dispatcher, stash and API suites.

## 3. Explain Ask timeouts

- [ ] 3.1 Instrument both Ask overload families and their terminal outcomes. Test timeout, cancellation, a throwing message factory, failed send, failure reply, type mismatch, late reply and reply races.
- [ ] 3.2 Add the sampled HTTP demo, two actors, collector configuration and dashboard. Reproduce a blocked mailbox and a slow async dependency using controlled gates. Compare the two populations with metrics and follow a sampled exemplar to the emitting handler's logs.
- [ ] 3.3 Document histogram units and buckets, source names, outcome vocabulary, available dimensions, coverage limits and migration rules. Run API approvals, Native AOT smoke tests and the phase 0 comparisons.

**Release check** — Reproduce both causes of a 200 ms timeout without exporting business data. A late handler completion cannot change the caller's outcome.

## 4. Select detail and control volume

- [ ] 4.1 Compile and validate [selector rules](tracing.md) for actor type, path, message and default. Verify conflicts, ordinal path matching, Ignore and PropagateOnly. Reject unavailable entity selectors.
- [ ] 4.2 Add Detailed events for Tell, Forward, PipeTo, actor selection, async suspension and fan-out. Exercise continuations on another thread and multiple recipients of the same payload.
- [ ] 4.3 Add Diagnostic transitions for stash, behavior changes, lifecycle, supervision decisions, one-shot and recurring timers, routing and routees. Enforce event caps and exclude telemetry infrastructure.
- [ ] 4.4 Implement explicit root sampling percentages and rate limits. Provide a collector example for bounded latency and failure retention, including late spans and evictions. Test that child operations respect upstream decisions.

**Release check** — Compare expected and exported trace trees across all profiles. Publish matched and unmatched filter costs. Keep Forensic unavailable outside a session.

## 5. Investigate running systems

- [ ] 5.1 Implement [session admission](specs/actor-diagnostic-sessions/spec.md) and a local disposable handle. Verify installed-capability checks, memory reservation, concurrent overlap, trace limits and record limits with deterministic clocks.
- [ ] 5.2 Prove cancellation, expiry, disposal, application shutdown and in-flight completion races. Demonstrate a 60-second capture of up to 128 deliveries over 100 ms of queue wait without a tracing listener.
- [ ] 5.3 Implement the [flight recorder](specs/actor-flight-recorder/spec.md) with sequence and loss reporting, a bounded ring, concurrent snapshots and idle expiry. Reconstruct an unsampled Ask, restart and recovery from local observations.
- [ ] 5.4 Restrict Forensic data to matching sessions. Test denied attributes, invalid enrichment, slow readers and actor churn. Measure retained objects after expiry and termination.

**Release check** — Demonstrate bounded storage, predictable expiry and unchanged actor behavior under recorder saturation. No remote administration endpoint is required.

## 6. Cross process and module boundaries

- [ ] 6.1 Specify Artery trace metadata encoding, limits, negotiation and version behavior in a dedicated wire review. Verify legacy disabled bytes, both mixed-version directions, unknown metadata, invalid context and pool reuse.
- [ ] 6.2 Implement opt-in propagation, transport and serializer timings. Test remote Tell, Ask, Forward and batches across multiple nodes. Measure bytes per frame, throughput and allocations. Document classic transport coverage.
- [ ] 6.3 Observe membership, reachability, shard ownership, activation, passivation and handoff. Add entity selection through sharding integration. Verify rolling node restarts, region buffering and convergence using multi-node tests.
- [ ] 6.4 Observe recovery, replay, physical journal batches, logical persist duration and snapshot operations. Test mixed outcomes, bounded links, plugin failure and unchanged stored bytes. Deliver the slow recovery example.
- [ ] 6.5 Add operational queries, enabled and disabled comparisons and upgrade guidance for each module. Validate that local-only applications gain no transitive dependencies on optional modules.

**Release check** — Apply the [integration requirements](specs/actor-telemetry-integrations/spec.md) independently to each module. Exercise upgrade and rollback before enabling writes. Record any breaking change in the [1.6 ledger](../../../BREAKING_CHANGES_V1.6.md) in the same PR.
