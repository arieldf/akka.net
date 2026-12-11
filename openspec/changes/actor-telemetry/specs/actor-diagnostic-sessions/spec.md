## Purpose

Temporarily increase detail for a selected group, path, actor type, entity or message type on a running actor system.

## ADDED Requirements

### Requirement: Session admission is explicit and bounded

A local application call SHALL specify a selector, detail level, positive duration and finite capture limits. The system SHALL check installed capabilities, concurrent sessions, record counts, trace counts and memory limits before activation. Admission failure SHALL leave existing settings and sessions intact.

#### Scenario: Queue timing was never installed
- **WHEN** a session requests a mailbox wait threshold on a system without mailbox timing
- **THEN** admission SHALL report the missing capability without replacing mailboxes or restarting actors

#### Scenario: A second session exceeds the available budget
- **WHEN** activating a session would exceed a system limit
- **THEN** admission SHALL fail before allocating capture storage and the original session SHALL continue within its reservation

### Requirement: Overlap respects isolation and trace budgets

Each operation SHALL use the highest permitted detail among matching policies, produce at most one span and retain private observations separately per session. Hard exclusions and privacy rules SHALL remain effective. Trace limits SHALL count distinct admitted trace IDs per session. All observations SHALL consume record and byte budgets even without a trace.

#### Scenario: Two sessions select the same delivery
- **WHEN** one actor group has a Detailed session and a single matching entity has a Forensic session
- **THEN** the operation SHALL produce at most one processing span and only the Forensic session SHALL receive the local instance detail

#### Scenario: One trace visits many actors
- **WHEN** the final trace slot is in use and another hop of that trace arrives
- **THEN** the session SHALL allow that hop within its remaining time, record and byte limits and refuse new trace IDs

### Requirement: Capture has a deterministic end

Expiry, cancellation, disposal, exhaustion and system shutdown SHALL close admission idempotently. The system SHALL enforce monotonic deadlines even when cleanup timers run late, release expired state when idle and bound retention of completed results.

#### Scenario: The session ends during an asynchronous handler
- **WHEN** the session deadline passes during a suspended receive and disposal races its completion
- **THEN** the span SHALL finish exactly once and the closed session SHALL reject new observations while other sessions continue

#### Scenario: An operator requests the first slow deliveries
- **WHEN** concurrent deliveries exceed the wait threshold and fill the requested record count before expiry
- **THEN** the session SHALL freeze the first admitted matches, prevent later replacement and clear unread results after the retention period

#### Scenario: The actor system terminates with idle sessions
- **WHEN** termination runs with active sessions and unread captures
- **THEN** all timers, selectors, reservations and stored results for that system SHALL be released
