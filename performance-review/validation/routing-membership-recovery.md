# Consistent hashing, cluster membership and remembered-entity recovery

The three branches each change one production file. Each tested assembly was built in Release at its single-feature commit on `33d9226f02982fad4faafcc9002b14b0ff406a9c`. Both variants in each comparison used the same workload assembly and dependencies. For the baseline process, we replaced the one production assembly containing the change and verified the DLL hashes. [Branch verification and production paths](../pull-requests/verification.md)

BenchmarkDotNet 0.15.8 ran on .NET 10.0.14, macOS x64. The other review paused its builds and tests for the paired measurements. Each workload used four warmup iterations and eight measured iterations with a 100 ms target. We ran the baseline and candidate serially in separate processes and reversed their order in the second pair. The full table shows both comparisons, including smaller inputs and the cases where the new fast path does not apply.

## Measured operations

### Skip the membership event diff when gossip shares its member set

A seen-only update with 128 members allocated 39,602 → 0 B per membership-event diff in the first pair and 39,602 → 0 B in the second. The baseline took 41.20 µs and 40.01 µs. The patched fast path is short enough for per-call timing to be sensitive to benchmark overhead. Equivalent replacement sets and a member leaving exercise the full comparison.

When measured after the seen-only case, the 128-member distinct-set workloads took 7–13% longer. In fresh processes measuring just distinct sets with a longer warmup, equivalent sets took 42.49 → 41.95 µs and 42.08 → 42.37 µs. One member leaving took 44.03 → 42.49 µs and 42.48 → 42.62 µs. Equivalent eight-member sets remained 2–8% slower in the isolated run. The allocation saving applies to updates sharing the immutable member set.

### Reuse the consistent hash ring for a stable routee array

Selecting a destination among 512 stable routees took 1.22 µs → 65.29 ns in the first pair and 1.18 µs → 66.10 ns in reverse process order. Four stable routees took 59.77 ns → 43.23 ns in the first pair and 53.10 ns → 44.14 ns in reverse process order. The fixture rotates 128 precomputed string keys. It separately checks equal replacement arrays and alternating memberships that rebuild the ring.

All stable-array selections allocated 32 B on both builds. A distinct but equal four-routee array cost 52.87 → 75.28 ns and 50.37 → 77.28 ns when measured after the stable case. In fresh processes running only equivalent arrays with a longer warmup, it took 54.2 → 49.5 ns and 50.3 → 51.3 ns. The isolated 64- and 512-routee comparisons stayed within 3% of baseline. Applications passing a fresh array to every selection have a different workload from a stable router.

### Reuse the remaining entity set during constant-rate sharding recovery

With 5,000 remembered IDs, starting the first batch of five took 1.30 ms → 19.16 µs in the first pair and 1.25 ms → 24.40 µs in reverse process order. Five pending IDs took 65.85 µs → 63.40 µs in the first pair and 77.36 µs → 67.64 µs in reverse process order. Each operation creates and stops a local starter and verifies five dispatches. The timer interval, entity startup, journal and total shard-recovery time are outside the measurement.

The initial version subtracted even a batch containing every remaining ID. That version took longer at five IDs in both process orders, including the isolated five-ID control. Dispatching the complete set directly saved 510–605 B per five-ID operation against the original production baseline across the four final comparisons. The longer-warmup, five-ID-only timings were 35.58 → 11.45 µs and 15.44 → 12.78 µs. Actor startup and shutdown make the small-input timing variable.

## Full comparison

| Workload | Parameters | First pair, baseline → candidate | Reverse-order pair, baseline → candidate | B/op, first pair | B/op, reverse pair |
|---|---|---:|---:|---:|---:|
| ChangedMembership | RouteeCount=4 | 3.51 µs → 3.39 µs | 3.30 µs → 3.70 µs | 4,816 → 4,816 | 4,818 → 4,818 |
| ChangedMembership | RouteeCount=64 | 133.28 µs → 126.08 µs | 130.98 µs → 133.28 µs | 54,769 → 54,768 | 54,768 → 54,769 |
| ChangedMembership | RouteeCount=512 | 1.44 ms → 1.35 ms | 1.41 ms → 1.39 ms | 438,769 → 438,768 | 438,768 → 438,768 |
| EquivalentArray | RouteeCount=4 | 52.87 ns → 75.28 ns | 50.37 ns → 77.28 ns | 32 → 32 | 32 → 32 |
| EquivalentArray | RouteeCount=64 | 218.72 ns → 239.76 ns | 207.94 ns → 234.09 ns | 32 → 32 | 32 → 32 |
| EquivalentArray | RouteeCount=512 | 1.24 µs → 1.29 µs | 1.15 µs → 1.22 µs | 32 → 32 | 32 → 32 |
| StableArray | RouteeCount=4 | 59.77 ns → 43.23 ns | 53.10 ns → 44.14 ns | 32 → 32 | 32 → 32 |
| StableArray | RouteeCount=64 | 221.31 ns → 52.01 ns | 203.80 ns → 54.17 ns | 32 → 32 | 32 → 32 |
| StableArray | RouteeCount=512 | 1.22 µs → 65.29 ns | 1.18 µs → 66.10 ns | 32 → 32 | 32 → 32 |
| EquivalentMembers | MemberCount=8 | 2.47 µs → 2.77 µs | 2.42 µs → 2.86 µs | 3,056 → 3,056 | 3,056 → 3,056 |
| EquivalentMembers | MemberCount=128 | 42.29 µs → 45.21 µs | 40.43 µs → 45.25 µs | 39,602 → 39,602 | 39,602 → 39,602 |
| OneMemberLeaving | MemberCount=8 | 2.68 µs → 3.04 µs | 2.68 µs → 3.03 µs | 3,336 → 3,336 | 3,336 → 3,336 |
| OneMemberLeaving | MemberCount=128 | 40.88 µs → 45.49 µs | 40.74 µs → 46.12 µs | 39,882 → 39,882 | 39,882 → 39,882 |
| SeenOnly | MemberCount=8 | 2.43 µs → 0.80 ns | 2.45 µs → 0.74 ns | 3,056 → 0 | 3,056 → 0 |
| SeenOnly | MemberCount=128 | 41.20 µs → 0.64 ns | 40.01 µs → 0.64 ns | 39,602 → 0 | 39,602 → 0 |
| StartFirstBatch | PendingEntities=5 | 65.85 µs → 63.40 µs | 77.36 µs → 67.64 µs | 8,210 → 7,674 | 8,338 → 7,824 |
| StartFirstBatch | PendingEntities=100 | 39.45 µs → 26.06 µs | 41.59 µs → 39.12 µs | 14,033 → 8,487 | 14,047 → 8,353 |
| StartFirstBatch | PendingEntities=5000 | 1.30 ms → 19.16 µs | 1.25 ms → 24.40 µs | 327,758 → 8,656 | 327,754 → 8,771 |

The CSV includes both process orders, individual iteration values in nanoseconds, medians, standard deviations, and managed bytes per operation. [Measurements](routing-membership-recovery.csv)

Follow-up runs isolated the equal-routee-array case, both distinct-member-set cases and the five-entity starter case in fresh processes. The isolated controls used ten warmup iterations for routing and membership, twelve for the starter, and eight measured iterations with a 150 ms target. The CSV also retains the first sharding implementation at `9e7dbda34` on local branch `review/benchmarks/recovery-first-run` and identifies the separate five-ID comparisons for each version. [Control measurements and first sharding version](routing-membership-recovery-controls.csv)

## Reproduction

Each [PR body](../pull-requests/README.md) includes the tested branch, regression filter and benchmark command. For a source-level reproduction, create two disposable worktrees at the implementation commit. Restore only its production file from `33d9226f` in the baseline tree so both trees use identical benchmark code. Build the benchmark in Release in both trees. Run each branch’s benchmark filter with `--inProcess --warmupCount 4 --iterationCount 8 --iterationTime 100 --exporters json` in its own process. Alternate baseline then candidate, followed by candidate then baseline. Keep a separate artifacts directory for each process. All stages used .NET SDK 10.0.403.
