## Purpose

Preserve useful causal relationships and stable operational measurements across optional Akka.NET modules without requiring those modules for local applications.

## ADDED Requirements

### Requirement: Existing stream and log correlation remain authoritative

An instrumented actor SHALL expose the active handler context to user code, existing stream handoffs and logging. The extension SHALL reuse existing instrumentation and honor independent stream enablement.

#### Scenario: A stream returns work to an actor
- **WHEN** an actor offers a traced element, an async stage processes it and that stage sends a new actor message
- **THEN** enabled stages and both actor operations SHALL keep the same trace with no duplicate stage span and no unrelated dispatcher parent

#### Scenario: Log export is delayed
- **WHEN** two separately traced handlers log after awaiting and export occurs after both complete
- **THEN** each exported log SHALL carry the trace and span identifiers of its own emitting handler when the existing correlation processor is enabled

### Requirement: Remote context is optional and delivery-specific

Supported peers SHALL propagate bounded remote context separately from application serialization. Disabled operation SHALL preserve existing wire bytes. Unsupported paths SHALL preserve delivery and communicate the limits of trace coverage.

#### Scenario: Batched deliveries use a pooled envelope
- **WHEN** a traced message and an untraced message share a transport batch or reuse the same envelope storage
- **THEN** only the traced message SHALL receive its own remote parent and receiver wait SHALL use the local receiver clock

#### Scenario: A node is upgraded or rolled back
- **WHEN** messages cross an old and a new node in either direction
- **THEN** each peer SHALL decode the application payload and keep its sender semantics with no requirement to understand a new field

#### Scenario: Optional metadata is unusable
- **WHEN** an otherwise valid envelope has unknown or invalid trace data
- **THEN** the receiver SHALL discard unusable context, preserve message delivery and retain normal transport frame validation

### Requirement: Cluster state and sharded operations use bounded identities

Cluster instrumentation SHALL report an observer's membership and reachability view separately from locally owned shard and entity counts. It SHALL support logical entity spans and optional routing detail without emitting individual node or entity identifiers as metric dimensions.

#### Scenario: A member leaves and rejoins
- **WHEN** a membership snapshot is followed by duplicate status changes, removal and rejoin
- **THEN** the view SHALL count each current member once in its latest observed state and remove stale reachability entries

#### Scenario: A shard moves during a request
- **WHEN** a region buffers work and forwards it after handoff
- **THEN** the eventual entity delivery SHALL retain the original context on supported paths and local shard counts SHALL converge after ownership changes

#### Scenario: Routing details are enabled
- **WHEN** a diagnostic request triggers activation and later passivation
- **THEN** the available transitions SHALL be distinguishable from user processing without changing placement or delivery

### Requirement: Persistence separates logical work from physical storage

Persistence instrumentation SHALL preserve stored data and replay semantics. It SHALL distinguish recovery, replay, logical persistence, physical journal batches and snapshot operations with bounded measurement attributes.

#### Scenario: Recovery loads a snapshot and replays later events
- **WHEN** recovery succeeds or fails after loading a snapshot
- **THEN** it SHALL record the recovery outcome and observed replay count without creating a span for every historical event or persisting trace fields

#### Scenario: Writes from multiple actors share one batch
- **WHEN** a journal completes a batch containing distinct originating contexts
- **THEN** one physical measurement SHALL describe that batch with bounded links while each logical write retains its own completion outcome

#### Scenario: A plugin rejects a write or fails a snapshot
- **WHEN** a plugin reports a rejection or failure
- **THEN** instrumentation SHALL preserve that outcome and existing callbacks and SHALL exclude payloads, exception text and persistence identifiers from its observations
