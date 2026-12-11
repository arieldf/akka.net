## Purpose

Allow operators to diagnose actor delivery and processing delays without changing application messages or actor implementations.

## ADDED Requirements

### Requirement: Telemetry is isolated by actor system

The extension SHALL make activation explicit and idempotent per actor system. Existing lifecycle configuration SHALL retain its meaning.

#### Scenario: Two systems share a listener
- **WHEN** one system enables instrumentation twice and a second system only enables the legacy lifecycle flag
- **THEN** the first system SHALL report each observed event once and the second SHALL publish its existing events without producing the new measurements

#### Scenario: One system stops
- **WHEN** an instrumented system terminates
- **THEN** its subscriptions SHALL be removed while other systems continue reporting

### Requirement: Signal volume and attributes are controlled

The extension SHALL expose cumulative observable counters on `Akka.Telemetry` with unit `{event}`. It SHALL bound metric dimensions by the configured actor groups and classify each observed delivery problem exactly once. Reading the counters SHALL preserve the accumulated values.

#### Scenario: Many distinct entities receive messages
- **WHEN** different paths, entity IDs and message contents occur in the same configured actor group
- **THEN** those values SHALL appear in neither metric attributes nor automatically captured span attributes

#### Scenario: Concurrent publication between collections
- **WHEN** publishers send events faster than a listener collects them
- **THEN** each observed event SHALL increment one fixed counter without queueing the payload, waiting on an exporter or publishing another delivery problem

#### Scenario: Lifecycle collection is disabled
- **WHEN** the extension starts with the lifecycle flag explicitly off
- **THEN** it SHALL expose only `akka.actor.delivery.issues` with system and event labels for dead-letter, suppressed, dropped and unhandled events

#### Scenario: An actor gets a group alias
- **WHEN** the type override or, in its absence, the full CLR name maps to a configured group
- **THEN** `akka.actor.lifecycle` SHALL aggregate started, stopped and restarted events under that system and group and route unmapped values to `other`

### Requirement: Context belongs to a delivery

For supported local queues, tracing SHALL propagate the sending context per delivery and restore the prior ambient activity after execution. User messages, sender semantics and ordering SHALL remain unchanged.

#### Scenario: Reused payload
- **WHEN** two callers send the same object under different traced parents
- **THEN** each consumer span SHALL use the corresponding caller's context and the actor SHALL receive the original object

#### Scenario: Background traffic follows a traced message
- **WHEN** a message without a parent runs on the same dispatcher thread
- **THEN** it SHALL neither inherit a previous delivery's activity nor create a root span by default

#### Scenario: A custom mailbox cannot propagate context
- **WHEN** an existing queue lacks delivery metadata support
- **THEN** the configured queue SHALL remain in use and unavailable wait samples and parentage SHALL be omitted

### Requirement: Timing follows actual completion

Enabled timing instruments SHALL separate enqueue-to-processing delay from handler duration and measure completed operations independently of trace sampling.

#### Scenario: An asynchronous handler fails after resuming
- **WHEN** a handler suspends and later fails
- **THEN** its processing time SHALL include the suspension, record one failure and preserve the original supervision behavior

#### Scenario: The handler completes inline with tracing off
- **WHEN** an enabled processing histogram observes a handler returning an already completed task
- **THEN** it SHALL record a single processing duration without requiring an activity or adding a task continuation for tracing

#### Scenario: A listener fails
- **WHEN** a diagnostics callback throws while processing a user message
- **THEN** telemetry SHALL neither drop the message nor turn the callback failure into an actor failure

### Requirement: Ask and handler outcomes are independent

An instrumented Ask SHALL report exactly one terminal outcome while preserving the existing reply, timeout and cancellation semantics.

#### Scenario: A late reply follows a timeout
- **WHEN** the caller times out before the actor starts processing a traced request
- **THEN** the Ask SHALL end at timeout and subsequent processing SHALL retain the trace context without reopening the Ask

#### Scenario: Cancellation races the reply
- **WHEN** cancellation and a reply arrive concurrently
- **THEN** the recorded outcome SHALL match the winning task completion and preserve temporary reference cleanup

### Requirement: Instrumentation preserves the disabled delivery path

With delivery instrumentation disabled, the runtime SHALL preserve the public envelope and existing queue behavior, avoid per-message telemetry allocations, timestamps and tag construction, and retain existing actor scheduling and failure semantics.

#### Scenario: Event-only installation
- **WHEN** an application enables the event metrics extension without runtime timing or tracing
- **THEN** ordinary user deliveries SHALL use the existing queue representation and SHALL produce no actor processing spans
