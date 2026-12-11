# Persistence and reminders

Two small changes warranted measurement. In-memory persistence queries repeatedly copy the publisher's backlog when a subscriber requests one element at a time. SQL reminder cancellation selects each occurrence's full payload and reads only its key. The measurements below compare both candidates with code from checkout `33d9226f`.

## Candidates

- **In-memory read journal.** Replace the private immutable array with an actor-owned FIFO. Each single append creates a new array and copies its predecessors. Each partial drain copies the remaining suffix. All-events, tag, and persistence-ID event publishers can collect a backlog when a journal page arrives ahead of demand. Their default page limit is 100. Current/live persistence-ID enumeration also adds a batch of IDs through the same class. The candidate emits a complete requested batch before removing its elements, preserving the buffer if the callback throws. Queue capacity persists after a drain, which matters for a long-lived persistence-ID publisher that once saw a very large batch. [DeliveryBuffer](../../../src/contrib/persistence/Akka.Persistence.Query.InMemory/DeliveryBuffer.cs#L16) · [Replay and demand](../../../src/contrib/persistence/Akka.Persistence.Query.InMemory/AllEventsPublisher.cs#L91) · [Persistence-ID batches](../../../src/contrib/persistence/Akka.Persistence.Query.InMemory/CurrentPersistenceIdsPublisher.cs#L200) · [Default page limit](../../../src/contrib/persistence/Akka.Persistence.Query.InMemory/reference.conf#L15)
- **SQL reminder cancellation.** Add a key-only projection for `CancelAllRemindersForEntityAsync` while reusing the entity, completion and deadline predicates and chronological ordering. Keep the existing CLR key equality and response construction. Skipping the update when the SELECT yields no keys matters. Once any key qualifies, the UPDATE marks *all* incomplete occurrences for this entity, including expired occurrences omitted from the SELECT. Neither query needs the payload bytes to return the keys. SQLite, SQL Server and PostgreSQL each implement this pattern. The runner exercises SQLite. [SQLite](../../../src/contrib/reminders/Akka.Reminders.Sqlite/SqliteReminderStorage.cs#L451) · [PostgreSQL](../../../src/contrib/reminders/Akka.Reminders.PostgreSql/PostgreSqlReminderStorage.cs#L431) · [SQL Server](../../../src/contrib/reminders/Akka.Reminders.SqlServer/SqlServerReminderStorage.cs#L429)

## Measurements

The default-size buffer took **60.24 to 11.32 µs** to fill and drain one item at a time, saving roughly **84.7 KB per 100 events**. At width one, the absolute difference was 27 ns. This supports changing a backpressured publisher's private buffer. The gain in whole-query throughput will depend on journal and actor work. [Raw pairs](results.csv)

| Buffered events per page | Current µs/page | Queue µs/page | Current B/page | Queue B/page | Faster pairs |
|---:|---:|---:|---:|---:|---:|
| 1 | 0.123 | 0.096 | 32.1 | 0.1 | 9/9 |
| 100 | 60.240 | 11.315 | 84,789 | 67 | 9/9 |
| 500 | 333.550 | 33.675 | 2,024,043 | 1,111 | 9/9 |

For an entity with 1,000 occurrences and 4 KiB payloads, narrowing the SQLite SELECT reduced the measured **read plus update from 18.34 to 5.48 ms**. With 1,000 smaller payloads, the median saving fell to 0.46 ms and two pairs favored the current query. Ten small occurrences saved 19.5 µs. Prioritize the projection for SQLite workloads with frequent bulk cancellation of large entities or payloads. PostgreSQL and SQL Server require provider-specific timing. [Raw pairs](results.csv)

| Occurrences × payload | Operation | Current µs | Key-only µs | Current B | Key-only B | Faster pairs |
|---|---|---:|---:|---:|---:|---:|
| 10 × 128 B | Read keys | 77.4 | 60.0 | 5,600 | 3,824 | 9/9 |
| 10 × 128 B | Read + update | 136.1 | 116.6 | 6,984 | 5,208 | 9/9 |
| 10 × 4 KiB | Read keys | 84.9 | 60.0 | 5,600 | 3,824 | 9/9 |
| 10 × 4 KiB | Read + update | 179.1 | 150.4 | 6,984 | 5,208 | 8/9 |
| 1,000 × 128 B | Read keys | 1,900.0 | 1,063.8 | 45,920 | 44,144 | 9/9 |
| 1,000 × 128 B | Read + update | 3,931.8 | 3,473.7 | 47,304 | 45,528 | 7/9 |
| 1,000 × 4 KiB | Read keys | 12,177.9 | 1,178.3 | 45,920 | 44,144 | 9/9 |
| 1,000 × 4 KiB | Read + update | 18,341.1 | 5,478.6 | 47,304 | 45,528 | 9/9 |

Each table gives the per-variant median over nine alternating pairs. A faster pair has lower elapsed time for the candidate in that same round. The SQL reader consumes only the key in both variants, so a larger payload increases the database engine's work without a corresponding increase in measured CLR payload allocations.

## Coverage and exclusions

| Area reviewed | Decision |
|---|---|
| Persistent actor write batching and replay, durable producer queue, at-least-once redelivery, persistent FSM and serialization | Bulk writes create ordered callback and journal records with sequence numbers and per-actor sender state. Redelivery visits a bounded overdue batch and mutates the actor's current unconfirmed set as it sends. Removing a conversion needs workload evidence and coverage of failure/replay ordering. Production wire changes would overlap existing API design work. [Write batching](../../../src/core/Akka.Persistence/Eventsourced.cs#L625) · [Redelivery](../../../src/core/Akka.Persistence/AtLeastOnceDeliverySemantic.cs#L428) · [Queue recovery](../../../src/core/Akka.Persistence/Delivery/EventSourcedProducerQueue.cs#L308) · [Serializer API issue #6060](https://github.com/akkadotnet/akka.net/issues/6060) |
| Memory journal, write journal and event adapters, local and memory snapshot stores | Memory stores publish immutable state across asynchronous reads, and the memory journal keeps global offsets independent of per-ID sequence numbers. A mutable replacement would require a concurrency redesign. Local snapshot lookup sorts candidates and retries older snapshots when loading fails. Input size and filesystem cost are unknown. [Memory journal](../../../src/core/Akka.Persistence/Journal/MemoryJournal.cs#L48) · [Local snapshots](../../../src/core/Akka.Persistence/Snapshot/LocalSnapshotStore.cs#L80) · [Memory store race fixes](https://github.com/akkadotnet/akka.net/pull/8184) |
| Query plugin lookup and F# persistence API | Read journal instances are cached by plugin ID. F# typed command/event dispatch bypasses serializer lookup in the common case and delegates to core persistence for batching. [Query registry](../../../src/core/Akka.Persistence.Query/PersistenceQuery.cs#L25) · [F# actor](../../../src/core/Akka.Persistence.FSharp/FsApi.fs#L141) |
| Embedded SQLite write, read and snapshot paths | Journal writes already use prepared statements per connection and batch transactions. Reads use cursor bounds, ordering and page limits. Connections belong to long-lived workers. The prior review measured the tag ordering expression and index cost. [Journal writer](../../../src/contrib/persistence/Akka.Persistence.Embedded/Journal/JournalWriter.cs) · [Query SQL](../../../src/contrib/persistence/Akka.Persistence.Embedded/Query/QuerySql.cs#L38) · [Earlier SQLite timings](../../sqlite/README.md) |
| Reminder scheduling, batching, storage recovery, in-memory and SQL storage | Scheduler fetches are timer-debounced and account for storage recovery. Due and ack-timeout reads include recurrence/expiration and conditional state transitions. The common SQL adapter delegates to provider implementations. The prior review already measured the in-memory overview. [Scheduler](../../../src/contrib/reminders/Akka.Reminders/ReminderScheduler.cs#L277) · [SQL delegation](../../../src/contrib/reminders/Akka.Reminders.Sql/SqlReminderStorage.cs#L53) · [In-memory timings](../../reminders/README.md) |
| Entity reminder listings on all three SQL providers | Listings deserialize every row, log each unreadable payload, then apply skip/take to valid reminders. Putting OFFSET/LIMIT on the current SELECT can return fewer valid items or the wrong page. Stopping after a full valid page also loses later diagnostics. Excluded from the key-only cancellation benchmark. [Listing](../../../src/contrib/reminders/Akka.Reminders.Sqlite/SqliteReminderStorage.cs#L500) · [Unreadable listing regression test](../../../src/contrib/reminders/Akka.Reminders.Tests/Storage/ReminderStorageSpecBase.RecurringRollForward.cs#L123) |

## Existing issues and pull requests

The public issue/PR snapshot and targeted all-state searches were checked on December 11, 2026. `"DeliveryBuffer"` returned the closed 2016 proposal; adding `"inmemory"` returned zero. The implementing InMemory query PR is historical. Issue #7819 concerns intermittent tests in the same subsystem. [Original proposal #1846](https://github.com/akkadotnet/akka.net/pull/1846) · [InMemory implementation #6409](https://github.com/akkadotnet/akka.net/pull/6409) · [Query test issue #7819](https://github.com/akkadotnet/akka.net/issues/7819)

Searches for `"CancelAllRemindersForEntityAsync"` and `"CancelAllReminders" SQL` returned zero. The open retry/ack race and SQL timeout items affect mutation semantics, so the proposed projection preserves the current update and response conditions. The SQL Server clustered-key issue concerns schema design. The two earlier PRs introduced the providers and optional retry-policy column. [Retry/ack race #9081](https://github.com/akkadotnet/akka.net/issues/9081) · [SQL timeout issue #9187](https://github.com/akkadotnet/akka.net/issues/9187) · [Key length #9234](https://github.com/akkadotnet/akka.net/issues/9234) · [Reminder import #8946](https://github.com/akkadotnet/akka.net/pull/8946) · [Retry policy #8973](https://github.com/akkadotnet/akka.net/pull/8973)

## Reproduction and scope

Run from the repository root.

```sh
dotnet build -c Release performance-review/rescan/storage/StorageScan.csproj
dotnet performance-review/rescan/storage/bin/Release/net10.0/StorageScan.dll
dotnet performance-review/rescan/storage/bin/Release/net10.0/StorageScan.dll --measure > performance-review/rescan/storage/results.csv
```

The runner uses one warm-up pair and nine measured pairs per workload in alternating order. Buffer times and allocations are per page filled and drained, and SQLite figures are per entity operation. Thread-local managed allocation excludes SQLite's native memory. There is no actor mailbox, serialization, network transport, or disk commit in either measurement. [Fixture and comparison code](Program.cs)

The buffer fixture source-links the production class, reuses reference-type inputs, validates FIFO with every callback, and checks zero, negative, and unbounded demand and callback failure. At page size one every item is delivered immediately. Sizes 100 and 500 model a full page drained one request at a time. Setup overhead is amortized across repeated pages. The actual publishers may batch demand and deliver consecutive replay messages directly.

The SQLite fixture calls the same dialect methods as the production provider to create a current-schema table with its shipped indexes and to generate both the full SELECT and UPDATE. The candidate replaces only the SELECT column list and retains the dialect's FROM, WHERE and ORDER BY. The current provider passes a runtime flag for the optional retry-policy column. The fixture uses the default current-schema flag. The key-only projection works independently of that column. Both variants read via `GetString(GetOrdinal(...))` and use CLR ordinal key deduplication. The production key is a single-string record struct. [Provider SELECT and UPDATE](../../../src/contrib/reminders/Akka.Reminders.Sqlite/SqliteReminderStorage.cs#L466) · [Dialect](../../../src/contrib/reminders/Akka.Reminders.Sqlite/Internal/SqliteDialect.cs#L231) · [ReminderKey](../../../src/contrib/reminders/Akka.Reminders/ReminderProtocol.cs#L375)

Fixture rows include repeated keys, expired and completed occurrences, stale pending recurring reminders, an unrelated entity, and an unknown payload serializer. Before timing the fixture compares returned key order and affected row counts, and checks the absent-entity case. Each invocation uses a synchronous in-memory reader with fixed comparison times and an explicit transaction that rolls back to reset the data. Production also initializes and opens the connection, uses asynchronous calls and real UTC timestamps, then issues the SELECT and UPDATE separately. Concurrent cancellation, production disk commits, network transfer, and the actors delivering the cancellation response were outside the measurement.
