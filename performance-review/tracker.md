# Upstream overlap check

On December 11, 2026, upstream `dev` and the reviewed checkout both pointed to `33d9226f02982fad4faafcc9002b14b0ff406a9c`. The public GitHub API returned 353 open issues and 72 open PRs. We screened their titles and descriptions, queried open and closed items by feature and implementation name, and compared the nearest matches with local Git history. We checked changed-file lists for eight open PRs and read the remoting diff where the file matched. The conclusion “no direct match found” is bounded by that public snapshot. [Reviewed revision](https://github.com/akkadotnet/akka.net/commit/33d9226f02982fad4faafcc9002b14b0ff406a9c)

| Candidate | Existing work and disposition |
|---|---|
| Classic remoting inbound payload | **Direct overlap.** An open draft already changes `messageProtocol.Message.ToByteArray()` to `messageProtocol.Message.Memory` in the same method. The new benchmark also exercises a borrowed manifest and limits the fast path to the built-in primitive serializer. Share this evidence with the existing effort. [Open PR #8223 diff](https://github.com/akkadotnet/akka.net/pull/8223/files) · [Artery manifest work #9072](https://github.com/akkadotnet/akka.net/pull/9072) · [Outbound copy removal #9123](https://github.com/akkadotnet/akka.net/pull/9123) |
| Framing delimiter | A framing benchmark already ships. Its delimiter workload uses a single-message chunk. Extend it with a multi-byte delimiter, failed prefix matches and segmented inputs. The measured change advances the search cursor past a failed match. [Merged PR #8202](https://github.com/akkadotnet/akka.net/pull/8202) · [Memory and TCP migration #8132](https://github.com/akkadotnet/akka.net/pull/8132) |
| Sliding windows and Sink.Seq | An open PR adds stream materialization, buffer and stage benchmarks. Its file list covers different workloads. Prior work on the sequence sink also changed completion scheduling. Preserve that behavior when changing the accumulator. No direct implementation match found for advancing overlapping windows or building the terminal sequence. [Completion scheduling #8167](https://github.com/akkadotnet/akka.net/pull/8167) · [Open PR #3607](https://github.com/akkadotnet/akka.net/pull/3607/files) |
| FilePublisher FIFO | An open async file-sink PR works on the writer. Earlier file-source work fixed a test. The weaker source-queue result in this review is a reason to defer. [Open PR #5449](https://github.com/akkadotnet/akka.net/pull/5449/files) · [Merged PR #7850](https://github.com/akkadotnet/akka.net/pull/7850) |
| Reliable delivery chunk tail | Existing sharding throughput issue provides a place to compare deployment data. It reports bursts of messages. The measured change targets many chunks of one message. Test it separately from that issue's burst behavior and keep recovery coverage from earlier work. [Open issue #7734](https://github.com/akkadotnet/akka.net/issues/7734) · [Chunking introduction #6720](https://github.com/akkadotnet/akka.net/pull/6720) · [Chunk copy correction #6755](https://github.com/akkadotnet/akka.net/pull/6755) |
| Wildcard actor selection | An open optimization changes child-container internals. Reusing a matcher for siblings changes the selection loop in a different file. Existing wildcard and dead-letter behavior constrains the change. [Open PR #5050](https://github.com/akkadotnet/akka.net/pull/5050/files) · [Matching rules #3128](https://github.com/akkadotnet/akka.net/issues/3128) · [Recursive wildcard #4375](https://github.com/akkadotnet/akka.net/pull/4375) · [Dead letters #3466](https://github.com/akkadotnet/akka.net/pull/3466) |
| Consistent hashing | An open issue concerns changing the ring to 64-bit keys. The measured change skips comparing an identical routee array before using the existing ring. Retain the current hash and the fallback for a different array. [Open issue #8295](https://github.com/akkadotnet/akka.net/issues/8295) · [Ring memory fix #8324](https://github.com/akkadotnet/akka.net/pull/8324) · [Collision fix #8294](https://github.com/akkadotnet/akka.net/pull/8294) |
| HOCON single literal | Existing HOCON benchmark infrastructure and an open interface proof of concept cover this subsystem. The measured legacy lookup optimization has lower priority. [Open PR #5710](https://github.com/akkadotnet/akka.net/pull/5710/files) · [Existing benchmarks](../src/benchmark/Akka.Benchmarks/Hocon/HoconBenchmarks.cs) |
| Remembered-entity recovery | A previous fix covered timer interactions in the constant-strategy test. Reducing set reconstruction has to preserve throttle and retry behavior. No open work on this collection operation surfaced. [Throttle test #8361](https://github.com/akkadotnet/akka.net/pull/8361) · [Recovery implementation #5857](https://github.com/akkadotnet/akka.net/pull/5857) |
| Membership event diff | An earlier fix requires removal of an old incarnation to be published first. A fast return is valid for the identical immutable member-set instance. Distinct sets still take the full ordered diff. [Issue #8993](https://github.com/akkadotnet/akka.net/issues/8993) · [Merged ordering fix #9000](https://github.com/akkadotnet/akka.net/pull/9000) |
| Cluster pool placement | Prior work addressed startup and eligible nodes. Preserve node ordering, limits and local address normalization if pursuing a large-pool fast path. No direct match found. [Merged PR #4272](https://github.com/akkadotnet/akka.net/pull/4272) |
| SQLite tagged pages | The embedded provider shares its default schema with Akka.Persistence.Sql. Start with the query-only change. A composite index needs an explicit compatibility and migration decision for installed databases. The open embedded serialization issue concerns a different path. [Provider addition #8739](https://github.com/akkadotnet/akka.net/pull/8739) · [Open issue #8780](https://github.com/akkadotnet/akka.net/issues/8780) |
| In-memory reminder overview | Prior model-test work exercises this storage, and open SQL reminder issues address timeout and retry correctness. The count/minimum change preserves the in-memory active-row predicate and snapshot. No direct match found. [Model-test PR #8986](https://github.com/akkadotnet/akka.net/pull/8986) · [Open SQL issue #9187](https://github.com/akkadotnet/akka.net/issues/9187) |
| Multi-node log parsing | PR #9237 moved line handling off the process reader thread and merged during validation. The measured lookup runs later in the timeline collector. Recheck the log-heavy workload on the merged reader before attributing a CI improvement to the collector. Earlier work changes log settings. [Merged PR #9237](https://github.com/akkadotnet/akka.net/pull/9237) · [Issue #4215](https://github.com/akkadotnet/akka.net/issues/4215) |

We also found existing work on the default dispatcher, actor-path stringification, and the serialization rollout. Those efforts were excluded from the patch shortlist. [Dispatcher draft #9068](https://github.com/akkadotnet/akka.net/pull/9068) · [Actor-path draft #5046](https://github.com/akkadotnet/akka.net/pull/5046) · [Serialization epic #8675](https://github.com/akkadotnet/akka.net/issues/8675) · [MessagePack PR #9228](https://github.com/akkadotnet/akka.net/pull/9228)

## Search record

The linked queries cover both issue and PR results. Counts reflect the review date.

| Search | Matches |
|---|---:|
| [MultiNode "log level"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+MultiNode+%22log+level%22) | 3 |
| ["ActorSelection" performance](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22ActorSelection%22+performance) | 30 |
| ["ActorSelection" wildcard](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22ActorSelection%22+wildcard) | 12 |
| ["ConsistentHashingRoutingLogic"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22ConsistentHashingRoutingLogic%22) | 9 |
| ["DiffMemberEvents"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22DiffMemberEvents%22) | 7 |
| ["EventsByTag" SQLite](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22EventsByTag%22+SQLite) | 3 |
| ["FilePublisher"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22FilePublisher%22) | 1 |
| ["FileSource" performance](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22FileSource%22+performance) | 1 |
| ["Framing" delimiter](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22Framing%22+delimiter) | 4 |
| ["GetRemindersOverviewAsync"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22GetRemindersOverviewAsync%22) | 0 |
| ["HoconValue" performance](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22HoconValue%22+performance) | 2 |
| ["InMemoryReminderStorage"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22InMemoryReminderStorage%22) | 3 |
| ["PrimitiveSerializer"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22PrimitiveSerializer%22) | 2 |
| ["ProducerController" chunk](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22ProducerController%22+chunk) | 3 |
| ["RemainingChunks"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22RemainingChunks%22) | 0 |
| ["RememberEntitiesStarter"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22RememberEntitiesStarter%22) | 4 |
| ["SelectDeploymentTarget"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22SelectDeploymentTarget%22) | 0 |
| ["SeqStage"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22SeqStage%22) | 4 |
| ["Sink.Seq"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22Sink.Seq%22) | 11 |
| ["Sliding" in:title](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22Sliding%22+in%3Atitle) | 1 |
| ["Sliding" streams](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22Sliding%22+streams) | 3 |
| ["TimelineLogCollectorActor"](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22TimelineLogCollectorActor%22) | 1 |
| ["cluster router" routees](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22cluster+router%22+routees) | 51 |
| ["consistent hashing" performance](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22consistent+hashing%22+performance) | 6 |
| ["primitive serializer" remote](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22primitive+serializer%22+remote) | 10 |
| ["remember entities" constant](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+%22remember+entities%22+constant) | 7 |

## Follow-up implementation check

Six public GitHub searches repeated on December 11, 2026 covered open issues and PRs for `ConsistentHashingRoutingLogic`, “consistent hash”, `DiffMemberEvents`, “membership events”, `RememberEntityStarter` and “remembered entities”. The counts were 1, 4, 0, 1, 0 and 0. The related hashing issue proposes changing hash width. The membership search surfaced a request for sharding rebalance notifications. Neither item implements these changes. [Hashing issue #8295](https://github.com/akkadotnet/akka.net/issues/8295) · [Rebalance notifications #5487](https://github.com/akkadotnet/akka.net/issues/5487)

The parallel correctness review’s vacant-leadership fix changes another method in `ClusterEvent.cs`. Its commit `f5fe61357` and the member-diff commit `a56e1693d28e` merged cleanly in both orders. [Branch verification](pull-requests/verification.md)

The nine-branch check on December 11, 2026 found upstream `dev` at `7e1730f02794`, three commits beyond the reviewed base. They changed the LMDB flush-on-stop test and multi-node output handling, and removed the old ASP.NET sample. All nine implementation branches applied to that revision with identical patch contents. The pending log-parsing brief now calls for a whole-adapter comparison with the merged output reader. [LMDB test #9240](https://github.com/akkadotnet/akka.net/pull/9240) · [Multi-node output #9237](https://github.com/akkadotnet/akka.net/pull/9237) · [Sample removal #7457](https://github.com/akkadotnet/akka.net/pull/7457)

## Reminder overview and hosting conversion

Before implementing these two changes, we screened 61 open upstream PRs. Seven targeted GitHub searches across open issues and PRs returned zero matches. The implementation base was `b39399c4c`. [Reviewed upstream revision](https://github.com/akkadotnet/akka.net/commit/b39399c4c2a6034a283a906e67f3ef6a82e23738)

The reminder searches used `GetRemindersOverviewAsync`, `"reminder overview"`, `InMemoryReminderStorage`, and `"in-memory" "reminder" performance`. The hosting searches used `ConfigurationHoconAdapter`, `ToHocon`, and `"configuration" "GetChildren"`. Each query was scoped to open issues and PRs in this repository. [Reminder method search](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+is%3Aopen+GetRemindersOverviewAsync) · [Hosting adapter search](https://api.github.com/search/issues?q=repo%3Aakkadotnet%2Fakka.net+is%3Aopen+ConfigurationHoconAdapter)

| Finding | Closest upstream changes |
|---|---|
| [In-memory reminder overview](pull-requests/ready/reminder-overview.md) | Merged PR #9241 changed `DefaultShardRegionResolver` to use shard-region proxies. Its four changed files are disjoint from the overview patch. [#9241 changed files](https://github.com/akkadotnet/akka.net/pull/9241/files) |
| [Hosting configuration conversion](pull-requests/ready/hosting-config-conversion.md) | Open PR #8790 adds .NET MAUI hosting and an AOT check. Open PR #8873 backports xUnit 2 sender isolation. We compared their 35 and 16 changed files with the performance branches. Neither PR touched any of the 37 performance paths. [#8790 changed files](https://github.com/akkadotnet/akka.net/pull/8790/files) · [#8873 changed files](https://github.com/akkadotnet/akka.net/pull/8873/files) |

The two new patches also had zero changed-file overlaps with 83 local branches from the parallel correctness review. [Git verification](pull-requests/verification.md) · [Reminder and hosting validation](validation/reminder-overview-hosting.md)
