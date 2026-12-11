The sharding producer controller assigns consecutive sequence numbers to outgoing messages, but issued independent asynchronous store requests. With several messages in flight, a later request could reach the durable queue before an earlier request completed or retried. The durable queue expects consecutive sequence numbers.

Queue the assigned messages in the controller and issue one durable store request at a time. Retries keep the same message at the head until the store acknowledges it. Completion and failure callbacks carry the controller instance that issued the request, so a delayed callback after an actor restart cannot advance the new controller’s queue.

The regression sends two messages under one demand grant and injects an obsolete completion. It verifies that the durable queue receives sequence two only after it acknowledges sequence one, and that both confirmations reach the producer. The existing recovery tests exercise replay of unconfirmed messages.

On upstream `b39399c4c`, the durable queue received sequence two while sequence one was still unacknowledged. That control exercised ordering alone because the old internal callback carried no controller identity. With this patch alone, all three `DurableShardingSpec` tests passed in Release on .NET 10.
