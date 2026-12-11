With a durable `WriteAll`, acknowledgements from every remote replica could produce `UpdateSuccess` even if the local store rejected the write or never replied. The write aggregator tracked the local reply separately, but its final quorum calculation counted only outstanding remote acknowledgements. It also missed the local store’s `DeleteSuccess` reply.

Count the local replica toward the requested consistency level only after its durable store acknowledges the update or delete. A local rejection now produces `StoreFailure` when it prevents the quorum, and an outstanding local write times out when every replica is required. A lower quorum can still succeed if enough other replicas acknowledge.

The regression tests cover a local rejection and a local timeout after every remote node acknowledges `WriteAll`, and a successful durable delete after both local and remote acknowledgement.

On upstream `b39399c4c`, the first two tests received `UpdateSuccess`, and the acknowledged delete missed its three-second deadline. With this patch alone, all 16 `WriteAggregatorSpec` tests passed in Release on .NET 10.
