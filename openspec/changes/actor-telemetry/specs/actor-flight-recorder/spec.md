## Purpose

Retain an optional local timeline of actor activity even when traces are absent or sampling discards an operation.

## ADDED Requirements

### Requirement: Recording is optional and independent of export

The flight recorder SHALL be disabled by default and owned by one actor system. When enabled it SHALL accept eligible observations without a trace listener. Each record SHALL carry a sequence, monotonic observation time, operation and outcome. Available timings and correlation references SHALL distinguish the caller, target processing and lifecycle events.

#### Scenario: A late handler follows a timeout
- **WHEN** a recorded Ask times out, the target later processes the request and no trace was sampled
- **THEN** the snapshot SHALL show the timeout and processing as separate observations in local sequence order without inventing a trace ID

#### Scenario: An actor restarts during an investigation
- **WHEN** a Forensic session follows a selected actor through a failure, restart and recovery
- **THEN** the local timeline SHALL distinguish the two actor incarnations with separate opaque tokens and expose the observed transitions

### Requirement: Storage remains bounded under load

The rolling recorder SHALL enforce per-system record, byte and age limits including internal indexes and snapshot storage. It SHALL favor recent observations and expose gaps. Recording SHALL avoid blocking actor threads on readers, file access or exporters.

#### Scenario: A slow reader overlaps multiple writers
- **WHEN** readers hold a snapshot while concurrent writes exceed ring capacity
- **THEN** readers SHALL see only complete records and detect missing observations through sequence numbers and loss counts, and writers SHALL remain bounded

#### Scenario: An idle system reaches the retention deadline
- **WHEN** a record exceeds the configured age with no further traffic
- **THEN** it SHALL be unavailable to new readers and its stored data SHALL be reclaimed by scheduled cleanup

### Requirement: Sensitive data stays outside capture

The recorder SHALL expose snapshots through local application access only. It SHALL retain no message objects, actor references, raw paths, entity IDs, payloads, exception text or baggage. Forensic enrichment SHALL be opt-in, limited to approved scalar fields within configured size limits and isolated from application behavior.

#### Scenario: Sensitive input arrives during a session
- **WHEN** a message contains private data and the matching selector includes an entity ID
- **THEN** neither value SHALL appear in snapshots, metric labels, span fields or automatic diagnostics

#### Scenario: An enrichment callback fails
- **WHEN** the callback throws or returns an unapproved or oversized value
- **THEN** instrumentation SHALL discard the invalid enrichment without formatting the payload, changing the handler outcome or invoking supervision
