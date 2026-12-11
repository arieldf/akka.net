# Performance pull requests

Each implementation branch contains one commit directly on `33d9226f02982fad4faafcc9002b14b0ff406a9c`, the reviewed `dev` revision. Each carries its production change, its regression tests and a runnable BenchmarkDotNet workload. The nine branches change disjoint files and can target upstream `dev` in any order. All nine also apply to upstream `dev` at `7e1730f02794` with identical patch contents. The `review/performance` branch collects the working changes, benchmarks, prior tracker checks and submission material for local use.

## Nine implementation branches

The first column links to a PR body that can be copied as written, including the scope, baseline measurements, controls and reproduction commands. The matching commit subject supplies the title.

| PR title and body | Local branch | Commit |
|---|---|---|
| [Advance past rejected delimiter candidates in Streams framing](ready/streams-delimiter.md) | `feature/perf-streams-delimiter` | `539de0e36271` |
| [Reuse the immutable tail of step-one sliding windows](ready/streams-sliding.md) | `feature/perf-streams-sliding` | `a1ac42197d96` |
| [Collect Sink.Seq elements with a per-stage immutable list builder](ready/streams-seq-sink.md) | `feature/perf-streams-seq-sink` | `4ed9c4c30897` |
| [Reuse immutable chunk tails in reliable delivery](ready/delivery-chunk-tail.md) | `feature/perf-delivery-chunk-tail` | `fc4d7f4035d8` |
| [Reuse adaptive routing weights for stable routees](ready/adaptive-routing.md) | `feature/perf-adaptive-routing` | `240e59ad2436` |
| [Carry forward GCounter totals on increment and delta reset](ready/gcounter.md) | `feature/perf-gcounter` | `aa01d4c4a595` |
| [Skip the membership event diff when gossip shares its member set](ready/membership-event-diff.md) | `feature/perf-membership-event-diff` | `a56e1693d28e` |
| [Reuse the consistent hash ring for a stable routee array](ready/consistent-hash-routees.md) | `feature/perf-consistent-hash-routees` | `72acd6fb7e38` |
| [Reuse the remaining entity set during constant-rate sharding recovery](ready/remembered-entity-recovery.md) | `feature/perf-remembered-entity-recovery` | `87b86496dffb` |

The measured performance comparisons and individual-branch checks are recorded separately. The original A/B comparisons used the production patches. While preparing PRs, the Sliding and Sink.Seq benchmarks moved into independent fixtures, and the reliable delivery and GCounter workloads moved from the review harnesses into their respective repository benchmark projects. Each branch can compile its benchmarks using its own dependencies. [Branch verification](verification.md) · [Streams and delivery measurements](../validation/README.md) · [Cluster routing and GCounter measurements](../validation/cluster.md) · [Consistent hashing, membership events and remembered entities](../validation/routing-membership-recovery.md)

## Remaining findings

Each brief identifies one future change, its source location, measured workload, relevant upstream work and the next test or decision. Eleven have a scoped follow-up. Three are on hold because the workload evidence is mixed or incomplete. The classic remoting finding has an existing upstream PR. Branch names for future implementations can follow `feature/perf-<brief filename without .md>`. Each brief is a one-file commit with the same reviewed base as the implementation branches. Use `git show <brief-commit>` to retrieve it independently. The shared experiment sources and results are available on `review/performance`.

The in-memory reminder overview and hosting configuration conversion have the clearest evidence among the remaining small changes. The overview improved at both 1,000 and 25,000 reminders. The hosting benchmark used the public conversion method and found its largest saving on a 150-section configuration at startup. For SQLite tag paging and cancellation, the next measurements should run through the shipped provider with the related correctness fixes. The wildcard actor selection prototype still needs a better one-child result.

| Finding | Scope or disposition | Brief commit |
|---|---|---|
| [Wildcard actor selection](candidates/actor-selection-wildcard.md) | Reuse the matcher across siblings and check the single-child regression. | `6a12ff8f3e36` |
| [Embedded SQLite tag queries](candidates/sqlite-tagged-pages.md) | Use the tag index ordering for forward pages with the shipped schema. | `a067896ccb6e` |
| [In-memory reminder overview](candidates/reminder-overview.md) | Count and find the earliest active reminder in one snapshot traversal. | `f033e596cd6b` |
| [Multi-node log parsing](candidates/multinode-log-parsing.md) | Measure remaining collector cost with the merged output-reader change. | `d1905d8ac3bf` |
| [Single-literal HOCON lookup](candidates/hocon-single-literal.md) | Optimize a repeated configuration read with a single literal. | `99158093517d` |
| [In-memory query buffering](candidates/persistence-query-buffer.md) | Reduce copies on publisher backlog and partial demand. | `26b5f86507be` |
| [SQLite reminder cancellation](candidates/reminder-cancellation-keys.md) | Project only ordered reminder keys when canceling an entity's reminders. | `2e4c97304344` |
| [Hosting configuration conversion](candidates/hosting-config-conversion.md) | Reuse each section's children when converting to HOCON. | `32af247b6e30` |
| [Cluster metrics sample updates](candidates/cluster-metrics-update.md) | Look up matching metrics by name while preserving smoothing order. | `797d9f070465` |
| [JSON object framing](candidates/json-object-framing.md) | Reduce whitespace checks and verify fragmented input in the public stage. | `c8d05e75e7b5` |
| [TestKit virtual scheduling](candidates/testkit-scheduler-idle.md) | Skip scans when an advance precedes the earliest due timer. | `9e3981c4d82f` |
| [DNS cache writes](candidates/dns-cache-writes.md) | Hold for an observed hit/write mix. Large-cache hits became slower. | `833da242eb6e` |
| [Cluster pool placement](candidates/cluster-pool-placement.md) | Hold for a size-sensitive design. Small-cluster placement became slower. | `04095b5b3725` |
| [FilePublisher queue](candidates/file-publisher-queue.md) | Hold for a public stream measurement with demand and cancellation. | `3bf7cf7c05f0` |
| [Classic remoting payload copy](candidates/classic-remoting-payload.md) | Attach evidence to the existing [PR #8223](https://github.com/akkadotnet/akka.net/pull/8223). | `c3d88fbda755` |

## Working on one change

Use the implementation branch as the GitHub PR head and `akkadotnet/akka.net:dev` as the base. For example, these local commands inspect the GCounter diff, display its submission text, and create a dedicated working directory.

```sh
git diff --stat origin/dev...feature/perf-gcounter
git show review/performance:performance-review/pull-requests/ready/gcounter.md
git worktree add ../akka-gcounter feature/perf-gcounter
```

For a future finding, start its own branch and worktree from the intended upstream base. Keep its regression tests and benchmark alongside the implementation. The evidence for a deferred finding can be read from `review/performance` while working on that branch. Recheck the linked upstream issues and PRs when preparing to submit. [Tracker snapshot and overlap decisions](../tracker.md)

To remeasure a submitted workload against its original baseline, use two disposable worktrees at the same implementation commit. In the baseline worktree, restore only that finding's production file from `33d9226f` so both worktrees use the same benchmark source. The production path for each is listed in the verification record.
