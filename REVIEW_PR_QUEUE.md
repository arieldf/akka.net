# Akka.NET adversarial review and PR queue

The 83 local topic branches below contain the changes from the review of `33d9226f02982fad4faafcc9002b14b0ff406a9c`. One row is one proposed PR. The queue itself lives on `review/pr-queue`. Each topic has its own commits and regression coverage. Seventy-nine topics target upstream `dev` independently, three are stacked on local prerequisites, and one follows upstream PR 8140. [Reviewed revision](https://github.com/akkadotnet/akka.net/commit/33d9226f02982fad4faafcc9002b14b0ff406a9c)

## Filing order

Start with LMDB transaction errors, durable quorum acknowledgements, SQLite snapshot replacement, and sharded producer ordering. These can report a successful write or lose a recovery point. The sharded confirmation API follows the ordering fix. The next group covers pending deliveries, bad recovery boundaries and CI verdicts that can hide a failure.

The first four now have individual PR descriptions, exact branch heads and an open-PR overlap check against the filing revision. [First four durability submissions](submissions/durability/README.md)

For a direct-to-dev topic, the command below shows exactly what would go into its PR. It works from the original checkout without switching branches or disturbing working changes.

```sh
git branch --list 'fix/review-*'
git diff --stat 33d9226f0...fix/review-lmdb-write-status
git log --oneline 33d9226f0..fix/review-lmdb-write-status
```

For a stacked topic, compare the child with the named prerequisite. File the parent against upstream `dev`. Once it lands, rebase only the child’s unique commits onto the updated upstream branch and file the child. While a parent is under review, a fork-local comparison can show reviewers the child-only diff. The package-smoke branch follows the same rule with PR 8140 as its parent.

To file a direct topic from a fork, set `FORK_REMOTE` to the Git remote for your fork and `FORK_LOGIN` to its owner.

```sh
git push "$FORK_REMOTE" fix/review-lmdb-write-status
gh pr create --repo akkadotnet/akka.net --base dev --head "$FORK_LOGIN:fix/review-lmdb-write-status"
```

Fifteen independent branches add a row at the top of the v1.6 migration ledger. When Git flags that file during a rebase, the following helper combines both sets of rows and keeps the topic row first. It checks the three index stages, preserves already-edited conflict files and leaves staging to the reviewer. Run it without `--apply` to print the proposed file.

```sh
git show review/pr-queue:resolve-review-ledger.py | python3 - --apply
```

Review the resolved file. Once it contains both changes, stage the ledger and run `git rebase --continue`.

The checks below ran on .NET 10 unless a row names a different tool. Counts shared by rows describe one combined run. Each of the eleven rows labeled “Shared Streams fixture run” participated in a run of 188 passing tests and five existing skips. The nine hosting, configuration, TestKit, discovery and event-stream branches passed six API approvals together.

## First submissions

| Change | Local branch and head | Focused verification |
| --- | --- | --- |
| Reject failed synchronous LMDB writes and retain a failed write-behind batch for retry | `fix/review-lmdb-write-status` <code>40abd1dfc</code> | 7 LMDB tests. Regression controls reproduced the incorrect success and the loss of a buffered sibling record after a real map-full error. Write-behind acknowledgements retain buffered semantics |
| Require successful durable writes to meet the requested quorum | `fix/review-durable-write-quorums` <code>94b0cffde</code> | 16 write-aggregator tests |
| Preserve the last committed SQLite checkpoint when a replacement fails | `fix/review-sqlite-snapshot-replacement` <code>959e2f5d6</code> | 32 embedded snapshot tests and 2 API approvals |
| Serialize durable sharded writes and disregard callbacks from an older producer | `fix/review-sharded-store-order` <code>9e23bfa13</code> | 3 ordering and recovery regressions |
| Return the committed sequence number through the typed sharded Ask API | `fix/review-sharded-durable-ask-stacked` <code>7841e593a</code><br>Base `fix/review-sharded-store-order` | 13 sharding delivery tests with its base |
| Clear incomplete chunk groups at durable queue recovery | `fix/review-producer-queue-partial-chunks` <code>bd1a7b3d0</code> | 8 passed and 1 existing skip |
| Restore typed F# aggregate checkpoints and recover pending at-least-once deliveries | `fix/review-fsharp-aggregate-snapshot` <code>ea56aaf63</code> | 25 across the three F# branches. all 3 checkpoint cases passed at the final tip, including an unconfirmed delivery |
| Enumerate a persistence batch once so events and callbacks stay aligned | `fix/review-persistall-single-enumeration` <code>644a3fb62</code> | 18 persistence tests |
| Track each member downed while the split-brain resolver holds a lease | `fix/review-sbr-held-lease` <code>16013c229</code> | 105 resolver tests |
| Report the final output flush error to the materialized result | `fix/review-output-sink-final-flush` <code>6b5cb6c86</code> | Shared Streams fixture run |
| Isolate materialized input streams and preserve partially read bytes | `fix/review-input-stream-isolation` <code>fa1633fe5</code> | Shared Streams fixture run |
| Fail multi-node runs when the fixture or test framework reports cleanup failure | `fix/review-multinode-cleanup-verdict` <code>216866bd5</code> | Both real xUnit adapters passed. Final rerun with the log branch on upstream #9237 passed 6/6 |
| Scan past unreadable timed-out reminders and keep them eligible for recovery | `fix/review-reminder-timeout-scan` <code>0b51b0071</code> | 54 SQLite contract tests and 52 storage tests on each of PostgreSQL and SQL Server. The unmodified Testcontainers timeout case passed separately on both |
| Recover unambiguous legacy binary-key maps and guard unsupported V2 map writes | `fix/review-ddata-byte-map-keys` <code>ec3c7dc9c</code> | 49 V2 boundary and serializer tests. Hold for the key migration decision below |
| Dispatch accepted reliable system messages in per-peer sequence order across connections | `fix/review-artery-system-dispatch-order` <code>242e2d4e3</code> | 15 acker and reconnect tests |
| Discard an already-numbered control envelope when its peer is replaced | `fix/review-artery-stale-numbered-envelope` <code>ec95b6664</code> | 24 delivery, restart and loopback reconnect tests |

## Runtime and operational correctness

| Change | Local branch and head | Focused verification |
| --- | --- | --- |
| Apply snapshot selection bounds in the in-memory store | `fix/review-memory-snapshot-ranges` <code>6b1f94deb</code> | 16 snapshot tests |
| Exclude abandoned temporary snapshots from recovery candidates | `fix/review-local-snapshot-temporary-files` <code>9e1419fbe</code> | 6 local snapshot tests |
| Honor the requested final offset in in-memory replay batches | `fix/review-memory-query-upper-bound` <code>36760c86e</code> | 16 query tests |
| Round-trip SQLite tags containing separator and quote characters | `fix/review-embedded-tag-roundtrip` <code>ef9397c88</code> | 11 SQLite/query compatibility tests |
| Reuse allocation state when a shard coordinator restarts | `fix/review-external-allocation-restart` <code>2c2dbc9e2</code> | 5 external allocation tests |
| Escape entity and shard path components for location queries | `fix/review-shard-location-escaping` <code>11d3ac465</code> | 4 shard query tests, including a two-node path |
| Clear cached cluster leadership when the leader becomes vacant | `fix/review-cluster-readview-vacant-leader` <code>f5fe61357</code> | 1 joined-cluster regression |
| Complete the resolver’s decision when a lease provider cancels | `fix/review-sbr-lease-cancellation` <code>caf0d3dba</code> | 5 lease outcomes |
| Use elapsed time for cluster stability and lease-release deadlines | `fix/review-sbr-monotonic-time` <code>360349728</code><br>Base `fix/review-sbr-held-lease` | 107 resolver tests with its base |
| Exclude zero-weight routees at cumulative bucket boundaries | `fix/review-routing-zero-weight` <code>05797aa74</code> | 6 weighted routee tests |
| Preserve the originating node’s moving average across repeated gossip | `fix/review-metrics-gossip-ewma` <code>c36df0839</code> | 13 metric and gossip tests |
| Return the original TCP connection command and socket cause on bind failure | `fix/review-tcp-local-bind-failure` <code>e680ecf7a</code> | 2 real loopback tests |
| Complete asynchronous UDP DNS sends and free the slot after failures | `fix/review-udp-async-dns` <code>bfeacca16</code> | 9 DNS and UDP tests |
| Track consecutive backslashes when framing JSON strings | `fix/review-json-framing-escapes` <code>d4a1a1beb</code> | Shared Streams fixture run |
| Handle the full configured simple-frame payload range | `fix/review-simple-framing-limit` <code>debaf2690</code> | Shared Streams fixture run |
| Complete a stream reference after its last buffered element drains | `fix/review-streamref-buffered-completion` <code>358f7e6bf</code> | Shared Streams fixture run |
| Ignore already-closed keys when enforcing the GroupBy substream limit | `fix/review-groupby-closed-key-capacity` <code>7f83486c4</code> | Shared Streams fixture run |
| Propagate the original cause when canceling a split substream | `fix/review-substream-cancellation-cause` <code>12304a493</code> | Shared Streams fixture run |
| Detach completed stages from a shared kill switch | `fix/review-shared-kill-switch-lifetime` <code>0a197960b</code> | Shared Streams fixture run |
| Finish TCP unbinding when the last pending flow initializes | `fix/review-tcp-unbind-initialized-flows` <code>1d9599b20</code> | Shared Streams fixture run |
| Release blocked stream writers and acknowledge drained output | `fix/review-output-stream-cancellation` <code>31ba190e3</code> | Shared Streams fixture run. final AsOutputStream suite 13/13 |
| Return a routee’s error to the sender during tail chopping | `fix/review-tail-chopping-failures` <code>4c20e6166</code> | 7 combined routing/mailbox/JSON cases |
| Account for unstashed messages in both priority mailboxes | `fix/review-priority-mailbox-unstash` <code>4769ed3e4</code> | 7 combined routing/mailbox/JSON cases |
| Preserve object fields when JSON also contains the primitive-marker key | `fix/review-json-primitive-wrapper` <code>bb12e1d48</code> | 7 combined routing/mailbox/JSON cases |
| Resume each suspended F# loop iteration before advancing | `fix/review-fsharp-loop-continuations` <code>84102a68a</code> | 25 F# tests across the three F# branches |
| Run deferred F# actor cleanup at actual actor termination | `fix/review-fsharp-actor-completion` <code>a850a60c7</code> | 25 F# tests across the three F# branches |
| Disambiguate generated files and diagnostics for like-named serializers | `fix/review-serializer-qualified-hints` <code>323de89b5</code> | 124 generator and runtime cases across the two generator branches |
| Generate distinct local identifiers for fields that collide with temporary names | `fix/review-serializer-field-locals` <code>93ccf9b16</code> | 124 generator and runtime cases across the two generator branches |
| Reject an unknown coordinated-shutdown phase before consuming the one-shot run | `fix/review-shutdown-phase-validation` <code>ac99c831e</code> | 58 combined shutdown, circuit breaker, and timeout cases |
| Apply the phase deadline when a shutdown callback blocks before returning a Task | `fix/review-shutdown-task-deadline` <code>2630814c4</code> | 58 combined shutdown, circuit breaker, and timeout cases |
| Preserve the shutdown reason’s process exit code after normal termination | `fix/review-shutdown-exit-code` <code>3500f1aaf</code> | 58 combined shutdown, circuit breaker, and timeout cases |
| Complete delayed calls with their original cancellation or exception | `fix/review-after-canceled-task` <code>8a75b3e19</code> | 58 combined shutdown, circuit breaker, and timeout cases |
| Report the time remaining to the scheduled circuit-breaker reset | `fix/review-circuit-breaker-reset-duration` <code>3d1522295</code> | 58 combined shutdown, circuit breaker, and timeout cases |
| Reopen the circuit when a half-open probe’s cancellation callback throws | `fix/review-circuit-breaker-cancellation-callback` <code>ff46410fc</code> | 58 combined shutdown, circuit breaker, and timeout cases |
| Discard queued control messages from canceled FSM timers | `fix/review-fsm-canceled-control-timer` <code>8a3ee9eb4</code> | 23 combined actor timer, stash, and delayed-task tests |
| Retain a custom WatchWith notification through stashing and redelivery | `fix/review-watchwith-stash` <code>811cbde6b</code> | 23 combined actor timer, stash, and delayed-task tests |
| Construct a lease once across concurrent lookups and retry failed constructors | `fix/review-lease-provider-construction` <code>af302d7e8</code> | 10 lease provider tests |
| Drain already-accepted work after a timed-out scheduler worker returns | `fix/review-scheduler-timeout-drain` <code>dde0db76c</code> | 11 scheduler and delayed-task tests |
| Allow a timer callback to initiate shutdown without waiting on itself | `fix/review-scheduler-self-dispose` <code>9723220bc</code><br>Base `fix/review-scheduler-timeout-drain` | 11 scheduler and delayed-task tests with its base |
| Resolve required actors against the current registry entry after replacement | `fix/review-requiredactor-replacement` <code>ab1442e42</code> | 16 hosting and registry tests |
| Evaluate predicates in timed TestKit expectations | `fix/review-testkit-timed-predicates` <code>32e93bde0</code> | 11 predicate tests |
| Bound the wait for a pending asynchronous assertion by the caller’s deadline | `fix/review-testkit-awaitassert-deadline` <code>57476aa28</code> | 7 deadline tests. Termination and EventStream fixtures passed 11/11 alone and 12/12 with partial unsubscribe |
| Parse IPv6 literals and optional ports in configuration discovery | `fix/review-discovery-ipv6-endpoints` <code>98c1555da</code> | 14 discovery tests |
| Preserve literal dotted keys during fallback composition | `fix/review-hocon-literal-fallback` <code>3c8c1d720</code> | 64 passed and 3 existing skips |
| Publish immutable wildcard trees across concurrent deployment updates | `fix/review-wildcard-index-publication` <code>bc11384ad</code> | 10 deployer tests |
| Retain the matching ancestor wildcard at an intermediate deployment path | `fix/review-wildcard-terminal-fallback` <code>cd7e40ab8</code> | 7 deployer and 5 Artery destination tests |
| Keep watching a subscriber that still has event-stream subscriptions | `fix/review-eventstream-partial-unsubscribe` <code>9eeca51f8</code> | 11 event-stream tests |
| Honor the host’s stop token and preserve the original startup failure | `fix/review-hosting-shutdown-deadline` <code>ae0373700</code> | 3 actual host lifecycle tests |
| Cache reflected Protobuf parsers by CLR type identity | `fix/review-protobuf-parser-identity` <code>7712305c2</code> | 11 Protobuf tests |
| Apply programmatic Hyperion settings to the serializer actually used | `fix/review-hyperion-programmatic-options` <code>c769d5d1c</code> | 11 Hyperion tests |
| Carry recursive selections and wildcard fan-out through remoting | `fix/review-remote-recursive-selection` <code>db4200423</code> | 2 serialization fixture tests |
| Honor serializer binding specificity and per-call fallback choice | `fix/review-serializer-binding-precedence` <code>21b9e0220</code> | 236 core serialization tests |
| Release discovery cancellation registrations when cluster-client actors stop | `fix/review-cluster-client-discovery-shutdown` <code>5e6d10e09</code> | 7 cluster-client discovery tests |
| Complete graceful TCP close before a handler registers | `fix/review-tcp-close-before-register` <code>54535dfc8</code> | Both new loopback cases and the existing handler-watch case passed. Wider close fixture 12/14. both failures reproduced on base |
| Fall back to a remote subscriber after removing the local registration | `fix/review-pubsub-local-tombstone` <code>429d0e6f1</code> | 4 mediator tests, including a two-node fallback |
| Verify certificate-store renewal without invalidating keys used by active handshakes | `fix/review-tls-store-key-lifetime` <code>d097c488e</code> | 8 real source and authenticated handshake cases passed across held and renewed keys, files and callbacks |

## Packaging, CI, diagnostics and samples

| Change | Local branch and head | Focused verification |
| --- | --- | --- |
| Validate the shipped provider migration scripts as the test inputs | `fix/review-reminder-migration-inputs` <code>5ffa7e987</code> | Five migration tests passed on each of SQLite, PostgreSQL and SQL Server, using the shipped SQL scripts |
| Handle DNS endpoints while logging a TCP stream cancellation | `fix/review-tcp-stream-remote-host` <code>df010408f</code> | Shared Streams fixture run |
| Bound log retries and surface permanent disk errors | `fix/review-multinode-log-failures` <code>4d077f7ad</code> | Two lock regressions and both adapters passed. Final combined check on upstream #9237 passed 6/6 |
| Run a Linux Native AOT canary and require its completion marker | `fix/review-reminders-aot-canary` <code>ba3bbd49b</code> | Linux x64 native publish, warning gate and fresh-process SQLite restore passed. macOS published successfully, then Gatekeeper blocked the native executable before startup |
| Emit machine-readable CPU benchmark CSV in every tested culture | `fix/review-benchmark-invariant-csv` <code>b7092862a</code> | Real seven-column output under de_DE and en_US |
| Include F# test projects in both incremental unit-test configurations | `fix/review-incremental-fsharp-tests` <code>091bdc3b6</code> | Both real JSON selectors checked using Microsoft.Extensions.FileSystemGlobbing |
| Run the AppConfig sample against the maintained SQLite persistence plugin | `fix/review-appconfig-example` <code>bef400afd</code> | Built and ran with the default and a changed XML database name |
| Compile a clean consumer for each packaged xUnit serialization TestKit | `fix/review-serialization-testkit-package-smoke` <code>4fe078d1c</code><br>Base `review/upstream-8140` | Built all six packages from upstream PR 8140 and compiled clean xUnit 2 and xUnit 3 consumers |
| Check decimal scale and formatting in the current culture across the core tests | `fix/review-semantic-formatter-culture` <code>a14d016a6</code> | 95/95 under both de_DE and en_US. eight base failures reproduced. Semantic logging approval passed in both cultures |
| Verify every buffered TCP byte and clean EOF even when the kernel confirms close early | `fix/review-tcp-confirmed-close-kernel-buffering` <code>c21a32670</code> | Real loopback transfer checked all 163,840 bytes and clean EOF. Pristine assertion failed before checking either |
| Exercise TLS closure with the contract supported by each negotiated version | `fix/review-tls-close-protocol-coverage` <code>ed88a5522</code> | Real TLS 1.2 request, reply and close passed on macOS. Local .NET 10 TLS 1.3 server capability was skipped |

## Filing dependencies and upstream ownership

- Use `fix/review-sharded-durable-ask-stacked` for the public sharded confirmation API. The proof branch `review/proof-sharded-durable-ask` is an alternate implementation of that same change and has no filing slot.
- PR 8140 contains the exact TestKit project-reference fix. The package-smoke branch adds CI verification for both xUnit package variants on its public head. The original local repair branch `review/proof-serialization-testkit-package` is retained as verification against the reviewed revision. File only the smoke test once the upstream change is available. [Existing packaging fix](https://github.com/akkadotnet/akka.net/pull/8140)
- The upstream maintainer confirmed four Reminders defects and took ownership of buffered acknowledgements during handover, unreadable timeout rows, configurable SQL identifiers, and the immutable settings builder. The local timeout-scan branch is available to that effort. It keeps unreadable rows recoverable and scans onward. SQLite passed locally. PostgreSQL and SQL Server need live service CI. Fixed-delay acknowledgement retries are deliberate in this version. A switch to exponential backoff needs a retry-policy decision. [Maintainer decision](https://github.com/akkadotnet/akka.net/pull/9207#issuecomment-7600270134) · [Retry tracking](https://github.com/akkadotnet/akka.net/issues/9186) · [Storage tracking](https://github.com/akkadotnet/akka.net/issues/9187)
- Upstream confirmed loss of unknown subtype data, inaccessible cross-assembly fields, missing nesting bounds and inconsistent cluster application-version errors in Serialization V2. The maintainers closed the bundled patch and retained these issues for the generator work. The subtype work depends on dispatch ordering. The two local generator branches in this queue address separate compile-time name collisions. [Maintainer decision](https://github.com/akkadotnet/akka.net/pull/9211) · [Field and subtype tracking](https://github.com/akkadotnet/akka.net/issues/9197) · [Nesting and version tracking](https://github.com/akkadotnet/akka.net/issues/9196) · [Dispatch ordering](https://github.com/akkadotnet/akka.net/pull/9125)
- PubSub topic-name decoding and subscriber acknowledgements already have upstream PRs. The local tombstone fix handles ordinary sending after removal of the last local registration. The pinned tree includes the first singleton proxy timeout fix, the sharding buffer wrapper fix, and the TCP handler-watch correction. [Topic-name PR](https://github.com/akkadotnet/akka.net/pull/9238) · [Acknowledgement PR](https://github.com/akkadotnet/akka.net/pull/9232) · [Singleton proxy](https://github.com/akkadotnet/akka.net/pull/9230) · [Sharding buffers](https://github.com/akkadotnet/akka.net/pull/9231) · [TCP/UDP lifecycle](https://github.com/akkadotnet/akka.net/pull/9229)
- The pinned revision includes earlier channel and hub lifecycle fixes, replica merge and write-behind fixes, and hosting, query and journal-reply fixes. The local LMDB status branch covers the storage engine’s actual write and commit result. Upstream merged a test-only cleanup of the LMDB fixture’s shutdown procedure at `2a0cb5356` after the review started. The local LMDB patch merges cleanly onto it. [Hub and stage fixes](https://github.com/akkadotnet/akka.net/pull/9208) · [Distributed data fixes](https://github.com/akkadotnet/akka.net/pull/9209) · [Hosting and persistence](https://github.com/akkadotnet/akka.net/pull/9204) · [LMDB fixture PR](https://github.com/akkadotnet/akka.net/pull/9240)
- The original scheduler lifecycle PR is in the pinned revision. The timeout branch verifies that admission closes and work accepted before the timeout drains when the worker returns. The self-disposal branch verifies that a scheduled callback can initiate shutdown and allow outstanding work to finish. [Original lifecycle work](https://github.com/akkadotnet/akka.net/pull/9224) · [Timeout tracking](https://github.com/akkadotnet/akka.net/issues/9226) · [Self-disposal tracking](https://github.com/akkadotnet/akka.net/issues/9225)
- File-level comparisons found direct overlap in the serialization TestKit project, the generator emitter, the multi-node runner and two TestKit implementation files. Recheck those files when rebasing. The packaging patch verifies a clean consumer, the generator patches address emitted names, and the runner log patch reports permanent write errors. [TestKit conversion](https://github.com/akkadotnet/akka.net/pull/8140) · [Generator ordering](https://github.com/akkadotnet/akka.net/pull/9125) · [Formatter defaults](https://github.com/akkadotnet/akka.net/pull/9165) · [Multi-node reader](https://github.com/akkadotnet/akka.net/pull/9237) · [TestKit nullability](https://github.com/akkadotnet/akka.net/pull/7790)
- Artery has two independently filable fixes for cross-connection dispatch and numbered messages held through a peer restart. The separate proposal `proposal/review-artery-peer-identity` (`3cc989ff6`) addresses delayed handshake replies and sender sequence resets across incarnations. It describes rolling upgrades and acceptance tests. Maintainer review is the next step for that wire change. Read the proposal with `git show proposal/review-artery-peer-identity:openspec/changes/artery-system-message-peer-identity/proposal.md`. [Artery tracking](https://github.com/akkadotnet/akka.net/issues/9032)
- The Protobuf parser patch preserves the earlier explicit descriptor registration. The Hyperion patch covers actor-system setup, and the cluster-client patch covers cancellation lifetime after an actor stops. Previous work in those areas addressed separate paths. The AppConfig sample referenced a project removed from the repository. [Protobuf registration](https://github.com/akkadotnet/akka.net/pull/8746) · [Hyperion configuration](https://github.com/akkadotnet/akka.net/pull/7364) · [Discovery rediscovery](https://github.com/akkadotnet/akka.net/pull/8426) · [SQLite project removal](https://github.com/akkadotnet/akka.net/pull/7559)
- Existing event-stream cleanup handles termination, while the local fix preserves the watch when only one of several subscriptions is removed. Earlier predicate and fallback changes supplied the entry points for the timed-matcher and literal-dotted-key regressions. [Event-stream cleanup](https://github.com/akkadotnet/akka.net/pull/5720) · [TestKit predicates](https://github.com/akkadotnet/akka.net/pull/6668) · [HOCON fallback injection](https://github.com/akkadotnet/akka.net/pull/4672)
## Compatibility decisions and closed leads

- The proposed DistributedData V2 binary-key guard changes which dictionary writes are accepted. .NET arrays use reference identity. Older unambiguous snapshots can be exported, but independent historical deltas do not carry enough identity information to reassemble the same key across records. Migrate binary keys to a key with value equality (for example a Base64 string) before enabling guarded writers. The 49-case suite includes older bytes, key descriptors and binary values. Hold this topic for a maintainer decision on existing deployments.
- Embedded SQLite intentionally ignores minimum snapshot bounds to match Akka.Persistence.Sql. Its compatibility test explicitly requires that behavior. Changing it would alter which existing snapshots a delete can remove. The in-memory bounds fix has an independent contract.
- F# at-least-once delivery aggregates that receive a state-only checkpoint need the preceding journal to reconstruct unconfirmed deliveries. Applications that prune the journal must explicitly restore domain state and delivery state together. The F# branch preserves explicit snapshot handlers.
- The wildcard fallback and serializer-binding changes can select a different deployment destination or serializer in ambiguous configurations. Read their migration ledger entries before rolling out. The actor registry exposes replacement. Its required-actor fix follows the current registration. Six DI lifecycle tests confirmed that actors dispose their own scopes at `PostStop`.
- The Streams `IOResult` success and failure constructors reflect the status they receive. The confirmed failure was in propagation of final buffered output errors, covered by the final-flush branch.

## Verification and remaining checks

The complete core test project passed 2,241 tests with 24 skips and zero failures. All 36 API approvals also passed in Release with the host’s default locale on `review/verified-integration` at `2eedd1241`. That snapshot includes all 82 topics based on the reviewed development revision and upstream’s single-file LMDB test correction from #9240. After upstream merged #9237, both runner branches were also applied to `7e1730f02`. All six real-adapter, disk-retry and output-drain checks passed at `63316f8e1`. Each end-to-end adapter fixture checked nine sample results. The separate PR 8140 smoke branch was tested against its actual upstream parent by packing six packages and compiling both clean consumers. The filing branches carry their individual migration entries. The verification snapshot omits the shared ledger. The combined LMDB, durable quorum and V2 serialization-boundary suite passed 62/62, including the updated upstream LMDB fixture.

An earlier combined core run on macOS recorded 2,220 passed, 16 failed and 23 skipped. Eight failures were culture-specific assertions reproduced on pristine source. Other failures included a TCP test that stopped before examining the bytes, an event-stream assertion whose inner timeout exhausted the outer deadline, and macOS certificate and TLS scenarios. The final 2,265-case core run includes the resulting test and documentation corrections.

Git confirmed 79 independent development-branch topics, three local dependent topics and one child of upstream PR 8140. All 82 development-based heads merge cleanly onto the last checked upstream head `7e1730f02`, including the merged multi-node runner PR and sample removal. All 83 passed `git diff --check`. Thirteen pairs touched the same source or test files and had zero source conflicts. Fifteen topics prepend a release-ledger entry, creating 105 pairwise documentation conflicts when combined. The queue’s helper combines those rows and preserves manual edits. A real topic rebase completed with only its own row in the resulting PR diff. The helper also refused non-additive changes and preserved manual conflict edits.

- **Reminders on Linux Native AOT.** The `RemindersAotCanary` job commands ran on Ubuntu 24.04 x64 using SDK 10.0.403 and source from `ba3bbd49b`. The warning checker accepted all 57 reported warnings against its 72-entry baseline. The published ELF executable verified in-memory delivery, rejection of an unregistered payload, SQLite delivery and acknowledgement, and recovery of a stored reminder in a new process. It printed `AOT CANARY OK` and exited 0.
- **Reminders on macOS Native AOT.** Managed execution completed a cross-process SQLite restart. The self-contained osx-x64 publish completed on .NET SDK 10.0.403, and its warning check found no new warnings. Both the canary and a small native control passed Mach-O validation. The control ran successfully. The kernel's child exit record reported SIGKILL and “Gatekeeper policy blocked execution” for the canary before application startup. The specific trust rule remains unknown. Native application behavior on macOS is still unverified. [Apple kernel exit-reason definitions](https://github.com/apple-oss-distributions/xnu/blob/main/bsd/sys/reason.h)
- **Live Reminders databases.** The full storage fixture passed 52/52 on PostgreSQL 16.16 and 52/52 on SQL Server 2022 Developer 16.0.4335.5. These broad runs used a temporary provisioning adapter to create a fresh database for each case on a real server. The original Testcontainers fixtures independently passed the timeout case and all five shipped-script migration cases on each provider. With the upstream provider code, the same timeout test failed on both providers with `UnreadablePayloadException`.
- **macOS transport coverage.** The isolated baseline verified three failures in the TLS fixture (23/26 passed). The closure and certificate-store branches exercise the supported TLS 1.2 exchange and key lifetime on this host. The local .NET 10 server cannot exercise a TLS 1.3 loopback pair. The earlier full run also had two intermittent temporary-keychain creation errors. A separate handler-death case logged `Aborted` but sometimes exceeded its two-second receive deadline after 98,304 bytes. Its cause remains open. [TLS 1.2 closure](https://datatracker.ietf.org/doc/html/rfc5246#section-7.2.1) · [TLS 1.3 closure](https://datatracker.ietf.org/doc/html/rfc8446#section-6.1) · [.NET 10 macOS TLS](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/libraries#tls-13-for-macos-client)
