# Detailed actor tracing and incident investigation

This design extends [local delivery instrumentation](design.md). The three independently testable capabilities are [trace selection](specs/actor-tracing/spec.md), [diagnostic sessions](specs/actor-diagnostic-sessions/spec.md) and the [flight recorder](specs/actor-flight-recorder/spec.md). Their names and settings are proposed.

## Choose the amount of detail

Tracing starts disabled. Once enabled, use Essential for ordinary application traffic. Each higher profile includes the previous profile's signals. Individual operation switches can narrow a profile. Keep timing collection and metric labels independent of trace detail.

| Profile | Additional observations | Intended scope |
| --- | --- | --- |
| Essential | `akka.actor.process` and `akka.actor.ask` spans, outcome and failure category | Application |
| Detailed | Mailbox wait in seconds when measured, send, forward, pipe completion and async suspension events | Selected message flows |
| Diagnostic | Stash, unstash, behavior changes, supervision, routing, timer and lifecycle events | Selected actors or paths |
| Forensic | Local timeline by opaque actor instance token and explicitly approved attributes | Expiring session only |

Use events for transitions on a recording span. Give an operation that can outlive its caller, such as an Ask, its own span. A restart after a span has ended belongs in the local timeline with a correlation reference where available. Limit events per span, report truncation once, and avoid per-recipient fan-out events by default.

## Resolve one policy per operation

Compile immutable rules at startup. Cache only the static actor match on the cell and refresh it on restart. Re-evaluate message type and active sessions at operation entry. Validate rules before publishing a replacement and keep the old policy on failure.

1. Apply system opt-in, installed capabilities, infrastructure exclusions and privacy restrictions. A matching `Ignore` drops Akka tracing and stops Akka context propagation for that hop. A matching `PropagateOnly` carries the incoming parent without an actor span. Ignore wins over propagation. Neither mode edits a caller-owned activity.
2. For recording rules, choose the first matching category in this order — exact message type, exact entity type and ID, actor path, exact actor implementation type, system default. More literal path segments win. Use ordinal comparisons over path elements without address or UID, with `*` for one segment and terminal `**` for a subtree. Resolve equal specificity by declaration order. Resolve entity identity only through a supported sharding integration.
3. Take the highest permitted detail from the base policy and matching sessions that have capacity. Emit at most one span for each operation. Keep private fields local to their matching sessions. Read the decision once for an operation, then check session lifetime and remaining budget before retaining data.

Filters act on the current operation. For example, an ignored health check creates no Akka span. A forwarding router using `PropagateOnly` passes the original parent through to the receiving entity. Send-side events use the sending actor's policy and the outgoing message exclusion. An actor's decision never changes metrics or the application's own logging and tracing policy.

## Causality and sampling

| Operation | Context rule |
| --- | --- |
| Tell, Forward, actor selection, broadcast | Carry the active operation's context per delivery. Forward preserves the original Akka sender. Siblings share a parent. |
| [PipeTo](../../../src/core/Akka/Actor/PipeToSupport.cs) | Capture at registration and apply to the success or failure delivery, even after the registering handler finishes. |
| One-shot scheduling | When opted in, carry the scheduling context and measure wait only after enqueue. Recurring ticks do not retain the creator's trace. |
| Stash | Preserve the initiating context for supported queues. Record each handling attempt independently and measure time stashed separately. |

Continue existing traces by default. For explicitly enabled roots, allow per-selector percentage sampling followed by a per-system rate limit using monotonic time. Apply these gates once at root creation. The application sampler still decides whether to record. Preserve unsampled parent context on supported paths. Populate expensive fields only on recording spans. The local recorder can run without a tracing listener.

For error or latency retention, provide a collector example that receives candidate spans before deciding which traces to keep. Include the processing and expected late replies in the decision window. Disclose the memory bound and how late spans and evictions affect completeness. A session cannot reconstruct spans discarded at the start of a trace.

## Incident workflow

An operator investigating delayed payments could use the local extension to request the first 128 completed deliveries to a payment actor group whose mailbox wait exceeded 100 ms over 60 seconds. A second session could target one entity with Diagnostic detail and a maximum of 500 distinct traces. Validate the request against the system's configured limits and capability set before enabling either session.

The proposed `StartTraceSession` returns a disposable local handle with status, remaining limits, a stop operation and snapshot access. A Forensic session on one node could show this sequence, even when tracing was never sampled.

| Elapsed | Actor token | Observation |
| --- | --- | --- |
| 0 ms | A | Started Ask |
| 200 ms | A | Ask timed out |
| 240 ms | B | Started processing after 240 ms in the mailbox |
| 248 ms | B | Handler failed |
| 249 ms | B | Supervisor chose restart |
| 253 ms | C | Replacement actor started |

Keep a local operation number across the Ask and its supported delivery so concurrent requests remain distinguishable. Use separate tokens for actor instances and keep the same replacement relationship in restart records.

* Keep an immutable set of active sessions per system. Use a monotonic deadline checked during admission and a timer to reclaim idle sessions. Disposal, cancellation, exhaustion, expiry and system termination close admission exactly once. Finishing an in-flight operation still closes its span. A closed session accepts no further records.
* Reserve bounded storage at admission. Count distinct trace IDs per session with a bounded set and cap events and bytes separately, including untraced work. Reaching the trace limit rejects new IDs while allowing admitted traces to finish within the other limits. A capture of the first matching records freezes when full. Return a bounded snapshot before clearing it or let unread results expire after a configured retention period.
* Separately, an opt-in rolling flight recorder keeps recent observations in a fixed-capacity ring per system. Store sequence, monotonic timestamp, operation kind, outcome, approved aliases, numeric durations and optional correlation IDs. Reserve opaque instance tokens for Forensic sessions. Correlate Ask and handler events separately, since the reply may lose the timeout race.
* Copy only complete records when reading. Report overwritten, contended and expired entries so readers can see gaps. Avoid waiting on an exporter, reader or file system from an actor thread. Bound snapshots and index storage under the same system memory budget. Clear expired data even when idle.

All control and snapshot access stays inside the process. Match paths and entity IDs in memory only. Forensic enrichment requires explicit application selection from bounded scalar fields, with finite keys and length limits. Drop any field that fails validation before storage. Retain no message objects, actor references, exception bodies, stack traces, baggage or rendered payloads. Never add instance or correlation identifiers to metric labels.

## Verification

Use deterministic clocks and controlled task gates for precedence, timeout, overlap and cancellation. Inspect emitted spans and exported tags with synthetic sensitive values. Verify that a blocked reader, throwing enrichment callback and failing listener leave actor behavior intact. Benchmark inactive and active policies, unmatched rules, concurrent sessions and a saturated recorder. Include retained memory after actor churn, session expiry and actor system shutdown.
