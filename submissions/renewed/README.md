# Akka.NET renewed review · 22 independent pull requests

Each title opens a PR description. Each branch has exactly one commit, tests and the same parent, [`c72d6108e`](https://github.com/akkadotnet/akka.net/commit/c72d6108e3a0949889e98ee2dab879085c3a4e1f), the local `origin/dev` used for this review. All 22 target `akkadotnet/akka.net:dev`. No topic depends on another. These are local proposals. Publishing requires an authenticated GitHub account and a fork.

Start with **01–04** for incorrect or missing data. **P1** had the largest measured allocation saving. **01, 09 and 16** include migration notes in the v1.6 ledger. When merging more than one of those branches, retain each proposed row at the top of the table. Their source and tests combined without manual changes.

## Branches

The last two columns show focused Release test results per change. Some runs exercised the same existing tests. The [manifest](manifest.json) records full commit IDs, titles and body filenames.

| ID | PR description | Branch | Commit | Passed | Skipped |
|---|---|---|---|---:|---:|
| 01 | [Preserve value types in reliable delivery chunks](01.md) | `fix/renew-delivery-value-chunks` | `b1b437077` | 108 | 0 |
| 02 | [Keep pending default values in GroupedWeightedWithin](02.md) | `fix/renew-weighted-pending` | `091511cfc` | 21 | 1 |
| 03 | [Advance in-memory persistence queries across filtered pages](03.md) | `fix/renew-filtered-replay` | `f766c4c7b` | 21 | 0 |
| 04 | [Remove expired inbox requests without losing messages](04.md) | `fix/renew-inbox-expiry` | `722b139d1` | 9 | 0 |
| 05 | [Resume demand after fully confirmed durable delivery](05.md) | `fix/renew-delivery-recovery` | `d2bb72a56` | 17 | 0 |
| 06 | [Retry the first delivery until confirmation](06.md) | `fix/renew-delivery-first-retry` | `75e01f4d8` | 18 | 0 |
| 07 | [Complete ScanAsync when supervision skips the final result](07.md) | `fix/renew-scan-completion` | `527011ac0` | 17 | 0 |
| 08 | [Release temporary actors used by persistence ID queries](08.md) | `fix/renew-persistence-id-asks` | `ed5f7f317` | 14 | 1 |
| 09 | [Return absent deltas for unchanged distributed dictionaries](09.md) | `fix/renew-dictionary-deltas` | `58b9f1d9b` | 36 | 0 |
| 10 | [Create a fresh Source.Cycle iterator per materialization](10.md) | `fix/renew-cycle-materialization` | `302e5bf38` | 31 | 0 |
| 11 | [Isolate SQLite persistence ID state per materialization](11.md) | `fix/renew-sqlite-id-state` | `4f614d961` | 38 | 1 |
| 12 | [Dispose SelectMany iterators on termination and replacement](12.md) | `fix/renew-selectmany-disposal` | `fdac7f1ec` | 43 | 0 |
| 13 | [Preserve the highest producer confirmation across stale replies](13.md) | `fix/renew-delivery-confirmations` | `c60cc19f0` | 17 | 0 |
| 14 | [Dispatch producer control messages before object payloads](14.md) | `fix/renew-delivery-object` | `1c07469ba` | 17 | 0 |
| 15 | [Keep inbox requests with identical deadlines distinct](15.md) | `fix/renew-inbox-deadlines` | `0ba737769` | 9 | 0 |
| 16 | [Hide removed multimap keys from public collection views](16.md) | `fix/renew-multimap-live-keys` | `0c2c5cb9a` | 37 | 0 |
| 17 | [Enforce the delta size limit on a single batched update](17.md) | `fix/renew-delta-batch-limit` | `b199b3be9` | 37 | 0 |
| P1 | [Stop scanning fully propagated delta histories](P1.md) | `feature/perf-renew-delta-cleanup` | `b208a23ef` | 36 | 0 |
| P2 | [Share durable queue state when confirming its head](P2.md) | `feature/perf-renew-ordered-confirmation` | `c097f18d5` | 10 | 1 |
| P3 | [Collect missing remoting sequences in one sorted set](P3.md) | `feature/perf-renew-remoting-nacks` | `e05ad2603` | 17 | 0 |
| P4 | [Allocate Grouped buffers on demand](P4.md) | `feature/perf-renew-grouped-buffer` | `b2ee33b5e` | 6 | 0 |
| P5 | [Avoid copying the stash before prepending messages](P5.md) | `feature/perf-renew-unstash` | `2fd084276` | 20 | 2 |

## Verification

Every patch was reapplied to the base in an isolated index. All 22 trees matched their branch commits exactly and passed `git diff --check`. The local branch `review/renewed-integration` at `e00df995d` combines the changes for verification. The local branch `review/renewed-pr-queue` keeps a copy of these PR descriptions under `submissions/renewed/`. Keep both review branches local.

| Combined Release checks on .NET 10 | Passed | Existing skips |
|---|---:|---:|
| Delivery, inbox and stash | 102 | 2 |
| Streams operators | 89 | 1 |
| In-memory persistence queries | 68 | 1 |
| Distributed Data dictionaries, selector and serialization | 174 | 0 |
| API approvals and snapshots | 36 | 0 |

The API suite initially passed 35 of 36 cases. A log snapshot rendered `123,45` under the host locale. With `LC_ALL=en_US.UTF-8 LANG=en_US.UTF-8`, all 36 passed without changing any approved files. Distributed Data logged 16 five-second actor-system shutdown warnings during teardown. These checks cover the affected areas and API approvals. They exclude the full solution and multi-node suites.

I reran the original four diagnostic programs against the integration build. All 17 reported failure cases showed the expected behavior. The raw results cover [delivery and inbox](evidence/runtime.txt), [Streams](evidence/streams.txt), [persistence](evidence/persistence.txt) and [Distributed Data](evidence/distributed.txt). The new runtime regression tests alone produced 11 failures and one passing zero-value control against the base. All 12 passed with the fixes.

## BenchmarkDotNet allocations

These short in-process measurements support allocation comparisons. Timing varied on the shared host. P2 compares both algorithms in one run. P5 also has a [longer baseline](evidence/P5-longer-before.md) and [longer changed run](evidence/P5-longer-after.md).

| Workload | Baseline report | Changed report |
|---|---:|---:|
| P1 · Five idle gossip ticks and cleanup, 10,000 synchronized keys | [31,099.85 KB](evidence/P1-before.md) | [1.21 KB](evidence/P1-after.md) |
| P2 · Confirm 512 queued messages in order | [7,362.62 KB](evidence/P2-both.md) | [205.70 KB](evidence/P2-both.md) |
| P3 · Extract an acknowledgement with 128 gaps | [660,045 B](evidence/P3-before.md) | [6,785 B](evidence/P3-after.md) |
| P4 · One item with group size 100,000 | [811.62 KiB](evidence/P4-before.md) | [419.19 KiB](evidence/P4-after.md) |
| P5 · Stash, release and drain 8,192 messages | [705.29 KB](evidence/P5-before.md) | [576.85 KB](evidence/P5-after.md) |

## Inspect or publish a single PR

From the repository root, use the topic ID and the GitHub name of an existing fork. The default preview runs locally. It verifies the branch and parent commit against the manifest, then prints the two commands for that topic. The example uses the original working directory. On the queue branch, set `queue=submissions/renewed`.

```sh
queue=renewed-review/pull-requests
git diff c72d6108e...fix/renew-delivery-value-chunks
python3 "$queue/publish.py" 01 --fork YOUR_LOGIN/akka.net
```

With GitHub CLI signed in and Git HTTPS access to the fork, add `--publish` to push the selected commit and open that PR against `dev`. The helper checks the fork and looks for an existing open PR from the same branch before pushing. It never switches branches or force-pushes. Check current upstream changes before filing. The local review did not check public duplicates.

## Import the bundle in another checkout

The companion `renewed-prs.bundle` is incremental. It needs the base commit shown above. Run these commands from a checkout containing that commit, setting `bundle` to the path of the bundle. Existing divergent branches are protected.

```sh
bundle=renewed-review/pull-requests/renewed-prs.bundle
git bundle verify "$bundle"
git fetch --atomic --no-tags "$bundle" \
  'refs/heads/fix/renew-*:refs/heads/fix/renew-*' \
  'refs/heads/feature/perf-renew-*:refs/heads/feature/perf-renew-*' \
  'refs/heads/review/renewed-*:refs/heads/review/renewed-*'
```
