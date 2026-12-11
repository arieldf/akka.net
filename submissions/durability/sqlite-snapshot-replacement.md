When an application saves a replacement snapshot at the same persistence ID and sequence number, SQLite preserves the committed row if serialization or the write fails. The shared snapshot store then handled `SaveSnapshotFailure` by deleting that row. Recovery could lose its last usable snapshot.

Add a protected `SnapshotStore(bool atomicSaves)` constructor for plugins whose saves are atomic. The embedded SQLite store opts in and relies on SQLite’s atomic write and rollback. The existing parameterless constructor keeps the compensating deletion for plugins that use it.

The regression stores a snapshot, attempts an unserializable replacement at the same sequence number, observes the failure, and loads the original payload. The change adds the constructor to both reference API baselines. [Embedded SQLite plugin](https://github.com/akkadotnet/akka.net/pull/8739)

On upstream `b39399c4c`, the final load returned no snapshot. With this patch alone, all 32 tests in `SnapshotBehaviorSpec` and `SqliteSnapshotStoreSpec` passed in Release on .NET 10. The API approvals for `Akka.Persistence` and `Akka.Persistence.Embedded` also passed on that host.
