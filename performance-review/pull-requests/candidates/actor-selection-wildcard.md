# Reuse the wildcard matcher across sibling actors

Construct the matcher lazily in the `SelectChildPattern` branch of `ActorSelection.DeliverSelection`. Reuse it for the remaining siblings in that traversal. Factor pattern translation out of `WildcardMatch.Like` so both paths retain the same regex options, escaping and culture. [Selection loop](../../../src/core/Akka/Actor/ActorSelection.cs#L248) · [Matcher](../../../src/core/Akka/Util/StringLike.cs#L28)

With one match among 128 siblings, local delivery sped up 10.2–11.5× and allocations fell from 436 KB to 4.3 KB per send. With one child, the candidate was 4–30% slower. Run the paired core runners with `--filter '*WildcardDelivery*'`. The harness waits for all 128 messages in each batch. [Runner instructions](../../core/README.md) · [Raw results](../../core/results.csv)

Check empty child sets, zero and multiple matches, recursive fan-out, culture-sensitive patterns and dead letters. Compare the one-child case before proposing the change. PR #5050 changes child-container internals and issue #3128 records existing matching semantics. [ActorSelectionSpec](../../../src/core/Akka.Tests/Actor/ActorSelectionSpec.cs) · [PR #5050](https://github.com/akkadotnet/akka.net/pull/5050) · [Issue #3128](https://github.com/akkadotnet/akka.net/issues/3128)
