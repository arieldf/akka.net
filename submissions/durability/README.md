# First four durability PRs

Each branch targets `akkadotnet/akka.net:dev` independently. The PR text for each change is linked below. The four patches were checked against [upstream `b39399c4c`](https://github.com/akkadotnet/akka.net/commit/b39399c4c2a6034a283a906e67f3ef6a82e23738).

| Proposed title and PR text | Branch | Head |
| --- | --- | --- |
| [Report failed LMDB writes and retry failed write-behind batches](lmdb.md) | `fix/review-lmdb-write-status` | `40abd1dfc` |
| [Count successful local durable writes toward the requested quorum](durable-write-quorums.md) | `fix/review-durable-write-quorums` | `94b0cffde` |
| [Preserve the committed SQLite snapshot when replacement fails](sqlite-snapshot-replacement.md) | `fix/review-sqlite-snapshot-replacement` | `959e2f5d6` |
| [Preserve sequence order when storing durable sharded deliveries](sharded-store-order.md) | `fix/review-sharded-store-order` | `9e23bfa13` |

All 60 focused tests passed, with zero skips, across the four isolated Release builds on .NET 10. This includes seven LMDB tests, 16 quorum tests, 32 SQLite snapshot tests, two API approvals and three sharding tests. All seven new regression cases failed on the upstream implementation. The sharding control exercised the ordering assertion alone because the callback signature changed.

The changed files of all 61 open upstream PRs were compared with these four patches. Two PRs touch the same files. The timers proof of concept changes how LMDB and sharding obtain their timer scheduler, plus unrelated entries in the Persistence API baselines. The compiler-warning PR adds a pragma around an equality declaration in `WriteAggregator.cs`. Neither implements one of the four fixes. [Timers proof of concept](https://github.com/akkadotnet/akka.net/pull/7741) · [Compiler-warning PR](https://github.com/akkadotnet/akka.net/pull/6670)

Searches of closed issues and PRs also found earlier work on starting the first LMDB flush timer, stopping the store in its shutdown test, and waiting for a sharding delivery child to terminate before reusing its name. [LMDB timer issue](https://github.com/akkadotnet/akka.net/issues/9192) · [LMDB fixture fix](https://github.com/akkadotnet/akka.net/pull/9240) · [Sharding child cleanup](https://github.com/akkadotnet/akka.net/pull/8869)

## Using the portable copy

The four branches also travel together in `first-four.bundle` in the handoff archive. An Akka.NET clone with upstream commit `33d9226f0` can import them with the commands below. The refspec creates the four local branches from the bundle.

```sh
git bundle verify /path/to/first-four.bundle
git fetch /path/to/first-four.bundle 'refs/heads/fix/review-*:refs/heads/fix/review-*'
```
