## Purpose

Let operators choose detail for an actor flow and predict the trace produced across asynchronous and filtered hops.

## ADDED Requirements

### Requirement: Profiles control spans and transition events

Tracing SHALL default to off and use Essential when enabled without a profile. Essential SHALL record eligible processing and Ask durations and outcomes. Detailed SHALL add available mailbox timing and message transitions. Diagnostic SHALL add actor lifecycle, supervision, behavior, timer and routing transitions. Forensic SHALL require a bounded diagnostic session. Operation switches and per-span event limits SHALL apply before emission.

#### Scenario: A handler stashes a request and changes behavior
- **WHEN** a Diagnostic handler stashes a request and calls Become on a recording span
- **THEN** the transitions SHALL appear as events on that span, with a separate processing attempt after unstash and no stash time charged to the next mailbox wait

#### Scenario: A handler generates more events than allowed
- **WHEN** a large fan-out exceeds the configured event budget
- **THEN** instrumentation SHALL cap event creation, mark truncation once and preserve all application deliveries

### Requirement: Selectors have deterministic priority

The system SHALL apply hard exclusions first, then resolve eligible profiles by exact message type, exact entity, path, exact actor type and system default in descending priority. More literal path segments SHALL take precedence, followed by declaration order. A selector SHALL require matching identity data.

#### Scenario: Actor, path and message rules overlap
- **WHEN** the actor type selects Essential, a matching path selects Detailed and one message type selects Diagnostic
- **THEN** that message SHALL use Diagnostic and another message to the same actor SHALL use Detailed

#### Scenario: A specific entity matches a broader path
- **WHEN** an entity rule and a path rule both match and no message rule applies
- **THEN** the entity rule SHALL win without adding its entity identifier to signals

#### Scenario: An excluded message crosses a selected actor
- **WHEN** an Ignore rule matches alongside a recording rule and PropagateOnly
- **THEN** the hop SHALL emit no Akka span or trace event and SHALL stop Akka context propagation without changing metrics

### Requirement: Transparent hops preserve causality

PropagateOnly SHALL preserve the incoming trace parent without an intermediate actor span. Supported forwarding, scheduling and completion paths SHALL carry the context of the originating operation independently of the executing thread.

#### Scenario: A hidden router forwards to several actors
- **WHEN** a PropagateOnly router forwards a traced message to multiple recording routees
- **THEN** the routee spans SHALL share the incoming parent while the original sender and route selection remain intact

#### Scenario: PipeTo completes on a different thread
- **WHEN** a registered task succeeds or fails after its handler has returned
- **THEN** the resulting delivery SHALL use the context captured at registration and restore the completion thread's previous context

#### Scenario: A periodic scheduler outlives its creator
- **WHEN** a recurring action is scheduled inside a traced handler
- **THEN** future ticks SHALL avoid retaining the creator's context and SHALL create no roots under the default policy

### Requirement: Sampling respects the application and trace boundaries

The system SHALL continue existing contexts by default. Explicit root policies SHALL support selector-specific percentages and a system rate limit. Instrumentation SHALL respect application sampling and keep metrics independent of the decision. Retention by outcome or latency SHALL require buffering candidates until the outcome is known.

#### Scenario: Sampling rejects an existing parent
- **WHEN** an unsampled context crosses a supported route under a session requesting more detail
- **THEN** instrumentation SHALL preserve the context without promoting it to a new sampled root

#### Scenario: Background work reaches the root limit
- **WHEN** selected unparented work exceeds the configured root allowance
- **THEN** the excess work SHALL produce no new roots while existing parented work continues

#### Scenario: A trace was discarded before an error occurred
- **WHEN** no candidate spans were retained for a failing operation
- **THEN** diagnostic output SHALL distinguish available local observations from an exported trace and SHALL avoid synthesizing missing spans
