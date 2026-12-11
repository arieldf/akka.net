# Cross-module instrumentation

Implement each boundary in the owning assembly. Keep optional modules out of the event extension's dependency graph. Consumers subscribe to the instrument names they need. All names below except existing Streams and logging APIs are proposals.

## Common conventions

* Use a stable operation name. Put the system, configured actor group and finite outcome on recorded spans. The optional message name comes from an allowlist. Exclude raw path, payload, persistence ID, shard ID, network address, exception text and entity keys.
* Durations use seconds and a monotonic clock within one process. Record each observation while the corresponding activity is current. Always distinguish unknown duration from zero. Count completed operations with histogram counts.
* Resolve a handler outcome as completed, faulted or canceled. An unhandled event is a separate delivery issue. For Ask distinguish reply, timeout, cancellation, failure reply, unexpected reply type and synchronous failure. Preserve the winning result when an actor replies after the caller stops waiting.
* Bound groups and destination categories at startup. Use OpenTelemetry resource attributes for service and deployment identity. SDK views control histogram buckets and additional series limits. Keep actor and request identifiers out of attributes before invoking the SDK.

## Local coverage and ownership

| Boundary | Responsibility | Acceptance example |
| --- | --- | --- |
| Send and enqueue | Hold the immutable parent per delivery. Capture the timestamp at actual queue entry. | A message buffered before startup keeps its parent. Time before enqueue is outside mailbox wait. |
| Dequeue and invoke | Measure wait and processing separately. Preserve order and actor-visible sender and message. | Two sends of one singleton under different contexts are distinguishable even with priority reordering. |
| Async receive | Decide once whether the invocation or scheduler completes the observation. Restore the thread's previous activity after each turn. | Inline, suspended, canceled and faulted receives each close once. A handler that starts detached work ends when its own task completes. |
| Stash and redelivery | Keep the source parent, end the original attempt and start a new wait on re-enqueue. | A long stash is visible separately from both waits and processing attempts. |
| Rejected or dropped send | Preserve failure and dead-letter behavior. Release delivery state on every exit. | A full bounded queue produces no fictitious receive or successful handling. |
| Unsupported custom queue | Keep its configuration and ordering. Report the missing capability once per queue type and system. | Handler duration remains available. Absent delivery context yields no parent or mailbox sample. |

Start with the built-in unbounded FIFO. Extend the test matrix to bounded FIFO, deque, priority, custom and calling-thread paths before advertising broad coverage. Exercise serializer verification and pre-start queue transfer separately. No side table keyed by payload identity can satisfy these scenarios.

## Streams and logging

An actor offering an element to a traced stream should use the [existing stream propagation](../../../docs/articles/streams/stream-tracing.md). Verify an async stage that sends a message back to another actor. Preserve existing fan-in links and fan-out parenting. Keep the stream interpreter's own infrastructure messages out of the default actor view. An application choosing actor spans alone incurs no stage spans from the extension.

For logs, keep the actor activity current while creating the log event, including after an await. Route through [the existing Hosting processor](../../../docs/articles/hosting/opentelemetry.md). Match the log to the emitting handler even when another message runs before export. The extension neither installs a second logging pipeline nor copies log text into spans.

## Remoting

Capture context before handing work to the outbound transport. In a separate wire design, specify a version, a maximum byte length and precise field encoding for W3C trace context in [Artery metadata](../../../src/core/Akka.Remote/Artery/ArteryEnvelopeCodec.cs#L369). Validate it against the transport's metadata rules before writing. Exclude baggage by default. Keep context on the individual envelope across buffering, batching and lane changes. Clear it before a pooled object can be reused.

| Sender and receiver | Required behavior |
| --- | --- |
| Both opted in and compatible | Reconstruct a remote parent before local enqueue. Attribute receiver queue time to the receiver. |
| Disabled, incompatible peer or classic transport | Preserve legacy bytes on the unchanged path. Report a trace boundary without a fabricated causal link. |
| Unknown or invalid trace fields in a well-framed message | Ignore the trace fields and process the application message. Keep the transport's existing invalid-frame behavior. |

Measure serialization and deserialization locally. Diagnostic transport spans are optional. Enable writes only after multi-node tests show that both rolling upgrade and rollback work. Require a byte-for-byte fixture with the feature off and a benchmark of extra bytes and allocations with the feature on.

## Cluster and sharding

Read an initial membership snapshot followed by [cluster events](../../../src/core/Akka.Cluster/ClusterEvent.cs). Maintain one state per member internally, reconcile duplicates, and expire departed members. Report member counts by status and reachability from the observing node. Do not sum these replicated cluster views across nodes.

Collect local shard and active entity counts by configured region from [ShardRegion](../../../src/contrib/cluster/Akka.Cluster.Sharding/ShardRegion.cs) and [Shard](../../../src/contrib/cluster/Akka.Cluster.Sharding/Shard.cs). Compare nodes in a dashboard. Ensure a passivation, relocation or restart cannot leave a stale count. Show a single logical entity processing span by default. Diagnostic detail adds routing, buffering, activation, passivation and handoff observations when available. Propagate context through suppressed infrastructure hops.

## Persistence

Measure recovery from entry to completion or failure in [Eventsourced](../../../src/core/Akka.Persistence/Eventsourced.cs). Attribute snapshot load and replay separately. Count replayed events without a span for every historic event. Use the current recovery context and never resurrect the context of an original writer.

Trace [journal writes](../../../src/core/Akka.Persistence/Journal/AsyncWriteJournal.cs) and [snapshot operations](../../../src/core/Akka.Persistence/Snapshot/SnapshotStore.cs) at actual completion. Distinguish successful, rejected, failed and canceled outcomes where supported. Count one physical batch duration and link the distinct participating contexts up to a configured cap. Keep logical persist latency separate. Bound labels to configured plugin aliases, operation and outcome. Test the existing journal and snapshot formats with instrumentation enabled and disabled.
