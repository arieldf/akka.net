LightningDB returns a result code from `Put` and `Commit`. The store ignored those codes, so a synchronous write could send its success reply after LMDB rejected the key. A failed write-behind flush could also discard records that were still pending.

Check each result before reporting a synchronous success or clearing the pending batch. A write-behind store still acknowledges a record when it buffers it. If the scheduled transaction fails, the store retains the batch and schedules another flush after the configured interval. A persistently failing record can keep the batch pending.

One regression sends an empty key to a real LMDB transaction and expects the configured failure reply. A second fills a 64 KiB LMDB map with a two-record write-behind batch, verifies that a fresh reader sees the rollback, then replaces the oversized value and advances the retry timer. Both records must be readable after the retry. The fixture also checks timer-driven flushes and store shutdown.

On upstream `b39399c4c`, the rejected key received a success reply, and the retry lost the other record in the batch. With this patch alone, all seven `LmdbDurableStoreSpec` tests passed in Release on .NET 10.

The first-write timer fix and its shutdown test cover when a flush starts. This change handles the result of the transaction once the flush runs. [First-write timer fix](https://github.com/akkadotnet/akka.net/pull/9209) · [Shutdown fixture correction](https://github.com/akkadotnet/akka.net/pull/9240)
